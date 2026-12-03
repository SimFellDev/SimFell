using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

public sealed record HealPair(int Id, string Name, int Target, double Time, HealingDone Engine, double Low, double High, LogHeal? Log)
{
    public bool WithinSpread => Log != null && Log.Raw >= Low - 1.0 && Log.Raw <= High + 1.0;
}
