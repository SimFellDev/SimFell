using System.Globalization;
using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine;

public static class IncomingHitLine
{
    public const string None = "none";

    public const string TargetKey = "target", CountKey = "count", SchoolKey = "school", PresetKey = "preset", AmountKey = "amount",
        IntervalKey = "interval", FirstKey = "first", BurstKey = "burst", BurstGapKey = "burst_gap", PeriodKey = "period",
        DurationKey = "duration", PhaseKey = "phase", SpreadKey = "spread", IntervalSpreadKey = "interval_spread", IntervalSigmaKey = "interval_sigma";

    public static IReadOnlyList<string> Keys { get; } =
        [TargetKey, CountKey, SchoolKey, PresetKey, AmountKey, IntervalKey, FirstKey, BurstKey, BurstGapKey, PeriodKey, DurationKey, PhaseKey,
         SpreadKey, IntervalSpreadKey, IntervalSigmaKey];

    public const double MaxIntervalSigma = 3;

    public const double MaxSpread = 2;

    public const string IntervalShapeProblem = "interval_spread and interval_sigma are two shapes of the interval: a line has one";

    public static IReadOnlyList<string> RequiredKeys { get; } = [TargetKey, SchoolKey, PresetKey, AmountKey, IntervalKey];

    public static IReadOnlyList<string> TargetNames { get; } = [.. Enum.GetNames<IncomingHitTarget>().Select(Snake)];

    public static IReadOnlyList<string> SchoolNames { get; } = [.. Enum.GetNames<DamageSchool>().Select(Snake)];

    public static IReadOnlyList<string> PhaseNames { get; } = [.. Enum.GetNames<IncomingHitPhase>().Select(Snake)];

    public static IReadOnlyList<string> PresetNames { get; } = [.. EffectCalculationPresets.All.Select(p => p.Name)];

    public const string CountTargetProblem = "count is for target random or not_tank";

    public const string PeriodProblem = "period and duration go together";

    public static string Format(IncomingHitKind kind)
    {
        var line = new StringBuilder(SimProfile.IncomingHit).Append('=').Append(kind.Name);
        void Add(string key, string value) => line.Append(',').Append(key).Append('=').Append(value);
        Add(TargetKey, Snake(kind.Target.ToString()));
        if (kind.Count != 1) Add(CountKey, Text(kind.Count));
        Add(SchoolKey, Snake(kind.School.ToString()));
        Add(PresetKey, kind.Preset);
        Add(AmountKey, Text(kind.Amount));
        Add(IntervalKey, Text(kind.Interval));
        if (kind.First is { } first) Add(FirstKey, Text(first));
        if (kind.Burst != 1) Add(BurstKey, Text(kind.Burst));
        if (kind.BurstGap != 0) Add(BurstGapKey, Text(kind.BurstGap));
        if (kind.Period != 0) Add(PeriodKey, Text(kind.Period));
        if (kind.Duration != 0) Add(DurationKey, Text(kind.Duration));
        if (kind.Phase != IncomingHitPhase.Any) Add(PhaseKey, Snake(kind.Phase.ToString()));
        if (kind.Spread is { } spread) Add(SpreadKey, Text(spread));
        if (kind.IntervalSpread is { } intervalSpread) Add(IntervalSpreadKey, Text(intervalSpread));
        if (kind.IntervalSigma is { } intervalSigma) Add(IntervalSigmaKey, Text(intervalSigma));
        return line.ToString();
    }

    public static IncomingHitKind Parse(string value)
    {
        var parts = value.Split(',').Select(p => p.Trim()).ToList();
        var name = parts[0];
        if (name.Length == 0) throw new FormatException("an incoming hit needs a name");
        if (name == None) throw new FormatException($"'{None}' is a pattern of no hit and has no keys");
        if (name.Contains('=')) throw new FormatException($"'{name}' is no name: a line starts with the kind's name");
        var values = new Dictionary<string, string>();
        foreach (var option in parts.Skip(1))
        {
            var assignAt = option.IndexOf('=');
            if (assignAt <= 0) throw new FormatException($"expected option=value, not '{option}'");
            var key = option[..assignAt].Trim();
            if (!Keys.Contains(key)) throw new FormatException($"'{key}' is not an incoming hit key ({string.Join(", ", Keys)})");
            if (!values.TryAdd(key, option[(assignAt + 1)..].Trim())) throw new FormatException($"'{key}' is given twice");
        }
        foreach (var key in RequiredKeys)
        {
            if (!values.ContainsKey(key)) throw new FormatException($"an incoming hit needs {key}=");
        }
        var target = Word<IncomingHitTarget>(values[TargetKey], TargetNames, "a target");
        var school = Word<DamageSchool>(values[SchoolKey], SchoolNames, "a school");
        var preset = values[PresetKey];
        if (EffectCalculationPresets.ByName(preset) == null) throw new FormatException($"'{preset}' is not a preset ({string.Join(", ", PresetNames)})");
        double? Optional(string key, Func<string, double> read) => values.TryGetValue(key, out var text) ? read(text) : null;
        var count = values.TryGetValue(CountKey, out var countText) ? Whole(countText) : 1;
        if (values.ContainsKey(CountKey) && target is IncomingHitTarget.Tank or IncomingHitTarget.All) throw new FormatException(CountTargetProblem);
        var period = Optional(PeriodKey, Seconds) ?? 0;
        var duration = Optional(DurationKey, Seconds) ?? 0;
        if (values.ContainsKey(PeriodKey) != values.ContainsKey(DurationKey)) throw new FormatException(PeriodProblem);
        if (values.ContainsKey(IntervalSpreadKey) && values.ContainsKey(IntervalSigmaKey)) throw new FormatException(IntervalShapeProblem);
        return new IncomingHitKind(name, target, school, preset, NonNegative(values[AmountKey]), Seconds(values[IntervalKey]), count,
            Optional(FirstKey, NonNegative),
            values.TryGetValue(BurstKey, out var burstText) ? Whole(burstText) : 1,
            Optional(BurstGapKey, NonNegative) ?? 0,
            period, duration,
            values.TryGetValue(PhaseKey, out var phaseText) ? Word<IncomingHitPhase>(phaseText, PhaseNames, "a phase") : IncomingHitPhase.Any,
            Optional(SpreadKey, Spread),
            Optional(IntervalSpreadKey, Spread),
            Optional(IntervalSigmaKey, Sigma));
    }

    private static double Sigma(string value) =>
        Number(value) is >= 0 and <= MaxIntervalSigma and var sigma ? sigma : throw new FormatException($"'{value}' is not an interval sigma from 0 to {Text(MaxIntervalSigma)}");

    private static string Snake(string name) =>
        string.Concat(name.Select((ch, i) => char.IsUpper(ch) ? (i > 0 ? "_" : "") + char.ToLowerInvariant(ch) : ch.ToString()));

    private static T Word<T>(string value, IReadOnlyList<string> words, string what) where T : struct, Enum
    {
        var at = words.ToList().IndexOf(value);
        return at >= 0 ? Enum.GetValues<T>()[at] : throw new FormatException($"'{value}' is not {what} ({string.Join(", ", words)})");
    }

    private static double Number(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? number
            : throw new FormatException($"'{value}' is not a number");

    private static double NonNegative(string value) => Number(value) is >= 0 and var number ? number : throw new FormatException($"'{value}' is below 0");

    private static double Seconds(string value)
    {
        if (Number(value) is not (> 0 and var seconds)) throw new FormatException($"'{value}' is not a number of seconds above 0");
        return SimTime.FromSeconds(seconds) > SimTime.Zero ? seconds : throw new FormatException($"'{value}' is less than 0.001 seconds");
    }

    private static double Spread(string value) => Number(value) is >= 0 and <= MaxSpread and var spread ? spread : throw new FormatException($"'{value}' is not a spread from 0 to {Text(MaxSpread)}");

    private static int Whole(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var whole) && whole >= 1
            ? whole
            : throw new FormatException($"'{value}' is not a whole number of at least 1");

    private static string Text(double value) => value.ToString(CultureInfo.InvariantCulture);
}
