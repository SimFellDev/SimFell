namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 66: "Each time you generate a Radiant Rune, a free Greater Heal of 20% efficiency is cast on a nearby ally,
/// preferring the player with lowest health. The additional heals triggered by Master of Triage do not trigger Rune of
/// Renewal healing." Tuning <c>ResourceGainFreeCast.DamageMultiplier</c> 0.2. UNVERIFIED: no Vigour slice of the patch has
/// the talent.
/// </summary>
public partial class MasterOfTriage : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        vigour.RunesGenerated += (ctx, runes) =>
        {
            for (int i = 0; i < runes; i++) vigour.GreaterHeal.FreeHeal(ctx, Constants.DamageMultiplier);
        };
    }
}
