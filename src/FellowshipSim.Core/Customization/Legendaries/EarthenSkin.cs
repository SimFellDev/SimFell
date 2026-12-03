using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class EarthenSkin : Legendary
{
    public const int BuffEffectId = 3139;

    public static readonly AuraDef Buff = AuraDef.Effect("Earthen Skin", BuffEffectId, Constants.BuffAfterDestroyedDuration,
        modifiers: StatModifier.More(StatType.Armor, Constants.BuffAfterDestroyedArmorMultiplier));

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<TwinSoulsBulwark>() is { } bulwark) bulwark.SiblingEnded += (_, time, _) => hero.Auras.Apply(Buff, time);
        hero.GetAbility<WindKick>()?.AddDamageMultiplier(Constants.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<RisingStorm>()?.AddDamageMultiplier(Constants.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<LashingStormkick>()?.AddDamageMultiplier(Constants.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<TwinSoulsArmyOfOne>()?.Sibling.AddDamageMultiplier(Constants.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<SpiritedVortex>()?.AddDamageMultiplier(Constants.BuffAfterDestroyedWindDamageIncrease);
        if (hero.GetAbility<ShatterEarth>() is { } shatterEarth)
        {
            shatterEarth.AddDamageMultiplier(Constants.BuffAfterDestroyedAbilityDamageIncrease);
            shatterEarth.Quake.AddDamageMultiplier(Constants.BuffAfterDestroyedAbilityDamageIncrease);
        }
        hero.GetAbility<StoneShield>()?.AddDamageMultiplier(Constants.BuffAfterDestroyedAbilityDamageIncrease);
    }
}
