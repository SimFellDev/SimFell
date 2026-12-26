using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

public abstract class DeathPrevention
{
    public const double LowestLandingShare = 0.30;

    public const double HighestLandingShare = 0.70;

    protected DeathPrevention(SimulationContext ctx) => ctx.DeathPrevention = this;

    internal abstract bool Covers(PartyMember member);

    internal abstract void Rescue(PartyMember member, double healing, DeathCause? cause, SimulationContext ctx);

    internal static double LandingHealth(PartyMember member, SimulationContext ctx) =>
        ctx.Outcomes.RollDeathPrevention(LowestLandingShare, HighestLandingShare, ctx) * member.Health.Max;
}
