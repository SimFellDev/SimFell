using System.Globalization;
using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine;

/// <summary>
/// The text of an <c>incoming_hit=</c> line of a sim's profile: one <see cref="IncomingHitKind"/> of the damage pattern, its
/// name then the keys of <see cref="Keys"/>, in the pattern of a <c>party_member</c> line.
/// <code>
/// incoming_hit=auto_attack,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=174.4,interval=0.888,phase=boss
/// incoming_hit=aoe,target=all,school=magic,preset=EnemyMagicalArea,amount=200,interval=10,burst=3,burst_gap=1
/// incoming_hit=dot,target=random,count=2,school=magic,preset=EnemyMagicalOT,amount=60,interval=20,period=1,duration=6
/// </code>
/// <c>target</c>, <c>school</c>, <c>preset</c>, <c>amount</c> and <c>interval</c> are in every line. A key the line leaves out
/// is its default: <c>count</c> 1, <c>first</c> one rolled interval, <c>burst</c> 1, <c>burst_gap</c> 0, no
/// <c>period</c> and <c>duration</c>, <c>phase</c> any, the pattern's <c>damage_spread</c> and
/// <c>damage_interval_spread</c> for <c>spread</c> and <c>interval_spread</c>, and no <c>interval_sigma</c> (a line has it or
/// <c>interval_spread</c>). <c>incoming_hit=none</c> is a pattern of no hit.
/// </summary>
public static class IncomingHitLine
{
    /// <summary>The value of the one line of a pattern of no hit.</summary>
    public const string None = "none";

    public const string TargetKey = "target", CountKey = "count", SchoolKey = "school", PresetKey = "preset", AmountKey = "amount",
        IntervalKey = "interval", FirstKey = "first", BurstKey = "burst", BurstGapKey = "burst_gap", PeriodKey = "period",
        DurationKey = "duration", PhaseKey = "phase", SpreadKey = "spread", IntervalSpreadKey = "interval_spread", IntervalSigmaKey = "interval_sigma";

    /// <summary>The keys of a line after the kind's name, in the order <see cref="Format"/> writes them.</summary>
    public static IReadOnlyList<string> Keys { get; } =
        [TargetKey, CountKey, SchoolKey, PresetKey, AmountKey, IntervalKey, FirstKey, BurstKey, BurstGapKey, PeriodKey, DurationKey, PhaseKey,
         SpreadKey, IntervalSpreadKey, IntervalSigmaKey];

    /// <summary>
    /// The highest <c>interval_sigma</c>: a log-normal interval of sigma 3 has a coefficient of variation of 90. The gaps of the
    /// default list's lines have coefficients of variation within a fight of 0.62 to 2.96 (sigma 0.57 to 1.51), each fight of equal weight, over the 41 whole-fight files of
    /// patch 0.5.1.0 (pattern-spikes/defaults.txt).
    /// </summary>
    public const double MaxIntervalSigma = 3;

    /// <summary>The problem of a line with both <c>interval_spread</c> and <c>interval_sigma</c>.</summary>
    public const string IntervalShapeProblem = "interval_spread and interval_sigma are two shapes of the interval: a line has one";

    /// <summary>The keys every line has.</summary>
    public static IReadOnlyList<string> RequiredKeys { get; } = [TargetKey, SchoolKey, PresetKey, AmountKey, IntervalKey];

    /// <summary>The words of <c>target</c>, in the order of <see cref="IncomingHitTarget"/>.</summary>
    public static IReadOnlyList<string> TargetNames { get; } = [.. Enum.GetNames<IncomingHitTarget>().Select(Snake)];

    /// <summary>The words of <c>school</c>: each <see cref="DamageSchool"/> in lower case.</summary>
    public static IReadOnlyList<string> SchoolNames { get; } = [.. Enum.GetNames<DamageSchool>().Select(Snake)];

    /// <summary>The words of <c>phase</c>, in the order of <see cref="IncomingHitPhase"/>.</summary>
    public static IReadOnlyList<string> PhaseNames { get; } = [.. Enum.GetNames<IncomingHitPhase>().Select(Snake)];

    /// <summary>The words of <c>preset</c>: the rows of <see cref="EffectCalculationPresets"/>.</summary>
    public static IReadOnlyList<string> PresetNames { get; } = [.. EffectCalculationPresets.All.Select(p => p.Name)];

    /// <summary>The problem of a <c>count</c> on a line whose target is <c>tank</c> or <c>all</c>.</summary>
    public const string CountTargetProblem = "count is for target random or not_tank";

    /// <summary>The problem of a line with one of <c>period</c> and <c>duration</c> alone.</summary>
    public const string PeriodProblem = "period and duration go together";

    /// <summary>The line's text: <c>incoming_hit=</c> and the value.</summary>
    public static string Format(IncomingHitKind kind)
    {
        var s = new StringBuilder(SimProfile.IncomingHit).Append('=').Append(kind.Name);
        void Add(string key, string value) => s.Append(',').Append(key).Append('=').Append(value);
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
        return s.ToString();
    }

    /// <summary>The kind of the value after <c>incoming_hit=</c>; a <see cref="FormatException"/> names the problem. Not for <see cref="None"/>.</summary>
    public static IncomingHitKind Parse(string value)
    {
        var parts = value.Split(',').Select(p => p.Trim()).ToList();
        string name = parts[0];
        if (name.Length == 0) throw new FormatException("an incoming hit needs a name");
        if (name == None) throw new FormatException($"'{None}' is a pattern of no hit and has no keys");
        if (name.Contains('=')) throw new FormatException($"'{name}' is no name: a line starts with the kind's name");
        var values = new Dictionary<string, string>();
        foreach (string option in parts.Skip(1))
        {
            int eq = option.IndexOf('=');
            if (eq <= 0) throw new FormatException($"expected option=value, not '{option}'");
            string key = option[..eq].Trim();
            if (!Keys.Contains(key)) throw new FormatException($"'{key}' is not an incoming hit key ({string.Join(", ", Keys)})");
            if (!values.TryAdd(key, option[(eq + 1)..].Trim())) throw new FormatException($"'{key}' is given twice");
        }
        foreach (string key in RequiredKeys)
        {
            if (!values.ContainsKey(key)) throw new FormatException($"an incoming hit needs {key}=");
        }
        var target = Word<IncomingHitTarget>(values[TargetKey], TargetNames, "a target");
        var school = Word<DamageSchool>(values[SchoolKey], SchoolNames, "a school");
        string preset = values[PresetKey];
        if (EffectCalculationPresets.ByName(preset) == null) throw new FormatException($"'{preset}' is not a preset ({string.Join(", ", PresetNames)})");
        double? Optional(string key, Func<string, double> read) => values.TryGetValue(key, out var v) ? read(v) : null;
        int count = values.TryGetValue(CountKey, out var c) ? Whole(c) : 1;
        if (values.ContainsKey(CountKey) && target is IncomingHitTarget.Tank or IncomingHitTarget.All) throw new FormatException(CountTargetProblem);
        double period = Optional(PeriodKey, Seconds) ?? 0, duration = Optional(DurationKey, Seconds) ?? 0;
        if (values.ContainsKey(PeriodKey) != values.ContainsKey(DurationKey)) throw new FormatException(PeriodProblem);
        if (values.ContainsKey(IntervalSpreadKey) && values.ContainsKey(IntervalSigmaKey)) throw new FormatException(IntervalShapeProblem);
        return new IncomingHitKind(name, target, school, preset, NonNegative(values[AmountKey]), Seconds(values[IntervalKey]), count,
            Optional(FirstKey, NonNegative),
            values.TryGetValue(BurstKey, out var b) ? Whole(b) : 1,
            Optional(BurstGapKey, NonNegative) ?? 0,
            period, duration,
            values.TryGetValue(PhaseKey, out var p) ? Word<IncomingHitPhase>(p, PhaseNames, "a phase") : IncomingHitPhase.Any,
            Optional(SpreadKey, Spread),
            Optional(IntervalSpreadKey, Spread),
            Optional(IntervalSigmaKey, Sigma));
    }

    private static double Sigma(string value) =>
        Number(value) is >= 0 and <= MaxIntervalSigma and var n ? n : throw new FormatException($"'{value}' is not an interval sigma from 0 to {Text(MaxIntervalSigma)}");

    // NotTank -> not_tank.
    private static string Snake(string name) =>
        string.Concat(name.Select((ch, i) => char.IsUpper(ch) ? (i > 0 ? "_" : "") + char.ToLowerInvariant(ch) : ch.ToString()));

    private static T Word<T>(string value, IReadOnlyList<string> words, string what) where T : struct, Enum
    {
        int at = words.ToList().IndexOf(value);
        return at >= 0 ? Enum.GetValues<T>()[at] : throw new FormatException($"'{value}' is not {what} ({string.Join(", ", words)})");
    }

    private static double Number(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n)
            ? n
            : throw new FormatException($"'{value}' is not a number");

    private static double NonNegative(string value) => Number(value) is >= 0 and var n ? n : throw new FormatException($"'{value}' is below 0");

    private static double Seconds(string value) => Number(value) is > 0 and var s ? s : throw new FormatException($"'{value}' is not a number of seconds above 0");

    // A spread of 2 or less: a roll of 1 ± spread / 2 is never below 0.
    private static double Spread(string value) => Number(value) is >= 0 and <= 2 and var n ? n : throw new FormatException($"'{value}' is not a spread from 0 to 2");

    private static int Whole(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1
            ? n
            : throw new FormatException($"'{value}' is not a whole number of at least 1");

    private static string Text(double value) => value.ToString(CultureInfo.InvariantCulture);
}
