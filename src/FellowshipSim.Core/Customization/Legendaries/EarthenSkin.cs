using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class EarthenSkin : Legendary
{
    public const int BuffEffectId = 3139;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Earthen Skin", BuffEffectId, t.Of<Tuning>().BuffAfterDestroyedDuration,
        modifiers: StatModifier.More(StatType.Armor, t.Of<Tuning>().BuffAfterDestroyedArmorMultiplier)));

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<TwinSoulsBulwark>() is { } bulwark) bulwark.SiblingEnded += (_, time, _) => hero.Auras.Apply(Buff, time);
        hero.GetAbility<WindKick>()?.AddDamageMultiplier(Tuned.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<RisingStorm>()?.AddDamageMultiplier(Tuned.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<LashingStormkick>()?.AddDamageMultiplier(Tuned.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<TwinSoulsArmyOfOne>()?.Sibling.AddDamageMultiplier(Tuned.BuffAfterDestroyedWindDamageIncrease);
        hero.GetAbility<SpiritedVortex>()?.AddDamageMultiplier(Tuned.BuffAfterDestroyedWindDamageIncrease);
        if (hero.GetAbility<ShatterEarth>() is { } shatterEarth)
        {
            shatterEarth.AddDamageMultiplier(Tuned.BuffAfterDestroyedAbilityDamageIncrease);
            shatterEarth.Quake.AddDamageMultiplier(Tuned.BuffAfterDestroyedAbilityDamageIncrease);
        }
        hero.GetAbility<StoneShield>()?.AddDamageMultiplier(Tuned.BuffAfterDestroyedAbilityDamageIncrease);
    }
}
