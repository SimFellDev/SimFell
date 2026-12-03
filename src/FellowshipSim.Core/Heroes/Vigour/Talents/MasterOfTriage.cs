namespace FellowshipSim.Core.Heroes.Vigour.Talents;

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
