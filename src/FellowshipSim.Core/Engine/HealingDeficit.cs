using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

public sealed class HealingDeficit(SimulationContext ctx) : DeathPrevention(ctx)
{
    public event Action<PartyMember, double, DeathCause?, SimulationContext>? Rescued;

    internal override bool Covers(PartyMember member) => true;

    internal override void Rescue(PartyMember member, double healing, DeathCause? cause, SimulationContext ctx) =>
        Rescued?.Invoke(member, healing, cause, ctx);
}
