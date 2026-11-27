namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 655: "When you cast Dawnbreaker Orb, and while it is active, each Radiant Rune you spend causes a free Greater Heal
/// of 25% efficiency to be cast on a nearby ally, preferring the player with lowest health. The additional heals triggered by
/// Dawn Strider do not trigger Rune of Renewal healing." Tuning <c>ResourceToFreeCast.HealMultiplier</c> 0.25. UNVERIFIED: no
/// Vigour slice of the patch has the talent.
/// </summary>
public partial class DawnStrider : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        vigour.RunesSpent += (ctx, runes) =>
        {
            if (!vigour.DawnbreakerOrb.IsActive(ctx.CurrentTime)) return;
            for (int i = 0; i < (int)Math.Round(runes); i++) vigour.GreaterHeal.FreeHeal(ctx, Constants.HealMultiplier);
        };
    }
}
