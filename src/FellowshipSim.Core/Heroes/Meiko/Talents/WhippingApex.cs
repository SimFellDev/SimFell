using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class WhippingApex : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<LashingStormkick>() is not { } lashing) return;
        lashing.KickLanded += (ctx, struck, stormfall) =>
        {
            int stacks = Math.Min(struck, Constants.InstantSelfDefensiveMaxStacks);
            if (stormfall && stacks > 0) hero.Auras.Apply(Serenity.Stacks, ctx.CurrentTime, stacks);
        };
    }
}
