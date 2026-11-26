using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

/// <summary>Party members an ability picks by their health.</summary>
public static class PartyTargets
{
    /// <summary>
    /// The living member with the lowest health share, the first in party order of equal shares; null with no member
    /// alive. It is the member that an action's <c>target_if=min:member.health.pct</c> picks (<c>AplTargetIf.SelectMember</c>
    /// keeps the first of equal values), and the value of <c>party.health.pct.min</c> is its health share. UNVERIFIED: the
    /// game's order among members of equal health.
    /// </summary>
    public static PartyMember? LeastHealth(SimulationContext ctx)
    {
        // By index: a foreach over the list interface allocates its enumerator.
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
