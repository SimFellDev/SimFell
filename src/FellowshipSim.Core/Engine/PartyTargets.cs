using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

public static class PartyTargets
{
    public static PartyMember? LeastHealth(SimulationContext ctx)
    {
        var party = ctx.Party;
        PartyMember? least = null;
        for (int i = 0; i < party.Count; i++)
        {
            var member = party[i];
            if (member.Health.IsDead) continue;
            if (least == null || member.Health.Share < least.Health.Share) least = member;
        }
        return least;
    }
}
