namespace FellowshipSim.Core.Engine;

internal interface IFightRecorder
{
    void Begin(int fight, int seconds);

    void WatchTargets(SimulationContext ctx);

    void End(SimTime duration, double targetSeconds, double bossSeconds, IReadOnlyList<PartyEnemy>? party);
}
