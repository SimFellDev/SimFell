using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

public sealed class PatternGroup(string name, IncomingHitTarget target, int count, IncomingHitPhase phase)
{
    public string Name { get; } = name;
    public IncomingHitTarget Target { get; } = target;
    public int Count { get; } = count;
    public IncomingHitPhase Phase { get; } = phase;

    public List<double> Amounts { get; } = [];

    public double BaseAmount { get; set; }

    public int Hits { get; set; }

    public int Casts { get; set; }

    public List<int> Bursts { get; } = [];

    public List<double> BurstGaps { get; } = [];

    public List<double> Periods { get; } = [];

    public List<double> Durations { get; } = [];

    public Dictionary<string, int> Presets { get; } = [];

    public Dictionary<DamageSchool, int> Schools { get; } = [];

    public Dictionary<SchoolPreset, int> SchoolPresets { get; } = [];

    public HashSet<string> Fights { get; } = [];

    internal List<PatternCast> CastList { get; } = [];

    public void Add(PatternGroup other)
    {
        Amounts.AddRange(other.Amounts);
        BaseAmount += other.BaseAmount;
        Hits += other.Hits;
        Casts += other.Casts;
        Bursts.AddRange(other.Bursts);
        BurstGaps.AddRange(other.BurstGaps);
        Periods.AddRange(other.Periods);
        Durations.AddRange(other.Durations);
        foreach (var (preset, count) in other.Presets) Presets[preset] = Presets.GetValueOrDefault(preset) + count;
        foreach (var (school, count) in other.Schools) Schools[school] = Schools.GetValueOrDefault(school) + count;
        foreach (var (schoolPreset, count) in other.SchoolPresets) SchoolPresets[schoolPreset] = SchoolPresets.GetValueOrDefault(schoolPreset) + count;
        Fights.UnionWith(other.Fights);
        CastList.AddRange(other.CastList);
    }

    public static double Median(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0) return double.NaN;
        var sorted = values.Order().ToList();
        return int.IsOddInteger(sorted.Count) ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }
}
