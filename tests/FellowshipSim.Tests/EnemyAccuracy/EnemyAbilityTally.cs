using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// One side's values of one creature's ability (the log's or the sim's), over one fight or over several merged
/// (<see cref="Add"/>). Each value is a sum or a list of samples, so the merge of several fights has every fight's.
/// </summary>
public sealed class EnemyAbilityTally
{
    public string Name { get; set; } = "";

    /// <summary>True when the ability is one of the creature's slots (its ID or a hit's log ID).</summary>
    public bool HasSlot { get; set; }

    /// <summary>The class of the ability's hits on the tank.</summary>
    public EnemyDamageClass Class { get; set; } = EnemyDamageClass.Physical;

    /// <summary>The casts completed: the log's <c>cast</c> events that are not <c>fake</c>, the sim's slot casts at their end.</summary>
    public long Casts { get; set; }

    /// <summary>The casts with a cast time begun and then completed or stopped.</summary>
    public long Begun { get; set; }

    /// <summary>The casts with a cast time begun and stopped before their end.</summary>
    public long Stopped { get; set; }

    /// <summary>The stopped casts a DPS hero stopped, with its seconds into the cast in <see cref="DpsStopSeconds"/>.</summary>
    public long DpsStopped { get; set; }

    public List<double> DpsStopSeconds { get; } = [];

    /// <summary>The stopped casts the party's crowd control stopped, with no interrupt (the sim's side alone).</summary>
    public long CrowdControlStopped { get; set; }

    /// <summary>The seconds from each instance's first event to its first cast of the ability.</summary>
    public List<double> FirstCasts { get; } = [];

    /// <summary>The seconds between an instance's consecutive casts of the ability.</summary>
    public List<double> Intervals { get; } = [];

    /// <summary>The casts with hits on members, and their distinct members, summed.</summary>
    public long HitCasts { get; set; }

    public long HitCastMembers { get; set; }

    /// <summary>The hits on members: every damage event of the log, and every hit and periodic tick of the sim.</summary>
    public long Hits { get; set; }

    /// <summary>The hits on members by <see cref="Role"/>.</summary>
    public long[] RoleHits { get; } = new long[RoleCount];

    /// <summary>The unmitigated amount of each hit that is not periodic, and of each periodic hit.</summary>
    public List<double> DirectHits { get; } = [];

    public List<double> PeriodicHits { get; } = [];

    /// <summary>The unmitigated damage on members by <see cref="Role"/>.</summary>
    public double[] RoleUnmitigated { get; } = new double[RoleCount];

    public double Unmitigated => RoleUnmitigated.Sum();

    /// <summary>The log's amount plus absorbed of every hit on members; 0 in the sim.</summary>
    public double Taken { get; set; }

    public static int RoleCount { get; } = Enum.GetValues<Role>().Length;

    /// <summary>
    /// Keeps each list of samples as its sorted values at every <paramref name="every"/>th place, from the middle of the
    /// first <paramref name="every"/>: the lists of a sim of many fights shrink in proportion to their size, so a merge of
    /// several weighs each by its count.
    /// </summary>
    public void Thin(int every)
    {
        if (every <= 1) return;
        foreach (var list in new[] { DpsStopSeconds, FirstCasts, Intervals, DirectHits, PeriodicHits })
        {
            list.Sort();
            var kept = new List<double>(list.Count / every + 1);
            for (int i = every / 2; i < list.Count; i += every) kept.Add(list[i]);
            list.Clear();
            list.AddRange(kept);
        }
    }

    public void Add(EnemyAbilityTally other)
    {
        if (Name.Length == 0) Name = other.Name;
        HasSlot |= other.HasSlot;
        Class = other.Class;
        Casts += other.Casts;
        Begun += other.Begun;
        Stopped += other.Stopped;
        DpsStopped += other.DpsStopped;
        CrowdControlStopped += other.CrowdControlStopped;
        DpsStopSeconds.AddRange(other.DpsStopSeconds);
        FirstCasts.AddRange(other.FirstCasts);
        Intervals.AddRange(other.Intervals);
        HitCasts += other.HitCasts;
        HitCastMembers += other.HitCastMembers;
        Hits += other.Hits;
        for (int i = 0; i < RoleCount; i++)
        {
            RoleHits[i] += other.RoleHits[i];
            RoleUnmitigated[i] += other.RoleUnmitigated[i];
        }
        DirectHits.AddRange(other.DirectHits);
        PeriodicHits.AddRange(other.PeriodicHits);
        Taken += other.Taken;
    }
}
