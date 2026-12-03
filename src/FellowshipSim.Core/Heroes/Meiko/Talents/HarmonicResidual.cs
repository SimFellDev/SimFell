using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class HarmonicResidual : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<StoneShield>() is not { } stoneShield || hero.GetAbility<TwinSoulsBulwark>() is not { } bulwark) return;
        stoneShield.LossMultipliers.Add(ctx => hero.IsCooldownReady(bulwark.Name, ctx.CurrentTime)
            ? 1.0
            : Constants.TauntTotemTalentDamageReductionWhileOnCooldownStoneShieldReductionScaler);
    }
}
