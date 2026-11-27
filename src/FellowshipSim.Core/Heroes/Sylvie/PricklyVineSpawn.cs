namespace FellowshipSim.Core.Heroes.Sylvie;

/// <summary>One Prickly Vine of Sylvie's garden, from its spawn to its wither.</summary>
public sealed class PricklyVineSpawn(SimTime ends)
{
    /// <summary>The vine's wither: 27 s after the spawn, or the end of the Enfeebling Rootsap it is commanded to.</summary>
    public SimTime Ends { get; internal set; } = ends;

    /// <summary>True from the Enfeebling Rootsap cast that commands the vine: it throws no more.</summary>
    public bool Commanded { get; internal set; }

    /// <summary>The first throw's event, before the throws begin.</summary>
    internal ScheduledEvent FirstThrow { get; set; }

    /// <summary>The vine's throws, from the first throw.</summary>
    internal PeriodicEffect? Throws { get; set; }
}
