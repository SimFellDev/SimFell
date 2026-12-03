namespace FellowshipSim.Core.Heroes.Vigour.Talents;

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
