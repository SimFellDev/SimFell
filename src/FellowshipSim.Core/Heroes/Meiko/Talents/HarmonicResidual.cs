using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 106: "While your Twin Souls: Bulwark is on cooldown your Stone Shield is reinforced, causing it to diminish by
/// 85% of the normal value when soaking damage." The stones' loss of a hit ×
/// <see cref="Constants.TauntTotemTalentDamageReductionWhileOnCooldownStoneShieldReductionScaler"/> while Twin Souls: Bulwark
/// cools down (game data: the Stone Shield monitor 5162 to 5357 under effect 3138's tag, row
/// <c>Meiko.TauntTotem.Talent.DamageReductionWhileOnCooldown.StoneShieldReductionScaler</c> 0.85).
/// </summary>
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
