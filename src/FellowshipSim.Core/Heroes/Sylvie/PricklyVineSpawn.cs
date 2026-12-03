namespace FellowshipSim.Core.Heroes.Sylvie;

public sealed class PricklyVineSpawn(SimTime ends)
{
    public SimTime Ends { get; internal set; } = ends;

    public SimTime WitherStarts { get; internal set; }

    public bool Commanded { get; internal set; }

    internal ScheduledEvent FirstThrow { get; set; }

    internal PeriodicEffect? Throws { get; set; }
}
