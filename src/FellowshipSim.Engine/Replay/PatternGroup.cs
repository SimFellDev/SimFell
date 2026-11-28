using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The logged casts of one line of a <see cref="PatternReading"/>: a generic kind's name, target, member count and phase,
/// with its hits' base amounts, presets and schools, its casts, their bursts, and a damage over time's period and duration.
/// </summary>
public sealed class PatternGroup(string name, IncomingHitTarget target, int count, IncomingHitPhase phase)
{
    public string Name { get; } = name;
    public IncomingHitTarget Target { get; } = target;
    public int Count { get; } = count;
    public IncomingHitPhase Phase { get; } = phase;

    /// <summary>The base amount of each landed hit that is no crit.</summary>
    public List<double> Amounts { get; } = [];

    /// <summary>The base amount of every hit: an avoided one at the mean of its ability's landed hits on its member in the fight.</summary>
    public double BaseAmount { get; set; }

    /// <summary>The hits, avoided ones among them.</summary>
    public int Hits { get; set; }

    /// <summary>The casts (a damage over time's: its applications of one source and time).</summary>
    public int Casts { get; set; }

    /// <summary>The casts of each burst: consecutive casts of one source instance and ability within <see cref="PatternReader.BurstGapSeconds"/>.</summary>
    public List<int> Bursts { get; } = [];

    /// <summary>The seconds between the casts of a burst.</summary>
    public List<double> BurstGaps { get; } = [];

    /// <summary>A damage over time's seconds between ticks, one value an application.</summary>
    public List<double> Periods { get; } = [];

    /// <summary>A damage over time's seconds from an application to its last tick, one value an application.</summary>
    public List<double> Durations { get; } = [];

    /// <summary>The hits of each preset name.</summary>
    public Dictionary<string, int> Presets { get; } = [];

    /// <summary>The hits of each school.</summary>
    public Dictionary<DamageSchool, int> Schools { get; } = [];

    /// <summary>The hits of each school and preset name.</summary>
    public Dictionary<(DamageSchool School, string Preset), int> SchoolPresets { get; } = [];

    /// <summary>The whole-fight files with a cast of the group.</summary>
    public HashSet<string> Fights { get; } = [];

    /// <summary>Each cast, in time order within a fight.</summary>
    internal List<PatternCast> CastList { get; } = [];

    /// <summary>Adds <paramref name="other"/>'s casts, hits and samples.</summary>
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
        foreach (var (k, v) in other.Presets) Presets[k] = Presets.GetValueOrDefault(k) + v;
        foreach (var (k, v) in other.Schools) Schools[k] = Schools.GetValueOrDefault(k) + v;
        foreach (var (k, v) in other.SchoolPresets) SchoolPresets[k] = SchoolPresets.GetValueOrDefault(k) + v;
        Fights.UnionWith(other.Fights);
        CastList.AddRange(other.CastList);
    }

    /// <summary>The median of <paramref name="values"/>; NaN for none.</summary>
    public static double Median(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0) return double.NaN;
        var sorted = values.Order().ToList();
        return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }
}
