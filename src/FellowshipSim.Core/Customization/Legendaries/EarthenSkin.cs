using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 665: "Once the Sibling of Earth created by your Twin Souls:Bulwark expires or is destroyed, you gain
/// Earthen Skin for 60 seconds, granting you 80% more Armor. You deal 20% more Wind Damage. Your Stone Shield and Shatter
/// Earth deal 20% more damage." The game data's changes list puts the 20% on Wind Kick, Rising Storm, Lashing Stormkick,
/// the Sibling of Wind (effect 1548), Shatter Earth's slam and quake (effects 1557, 1556), Spirited Vortex and Stone
/// Shield (effect 1572), all the time.
/// </summary>
public partial class EarthenSkin : Legendary
{
    public const int BuffEffectId = 3139;

    /// <summary>
    /// Effect 3139: Armor × <see cref="Constants.BuffAfterDestroyedArmorMultiplier"/> (MultiplyCompound) for
    /// <see cref="Constants.BuffAfterDestroyedDuration"/> s from the end of the Sibling of Earth (tuning
    /// <c>BuffAfterDestroyed.ArmorMultiplier</c> and <c>.Duration</c> of legendary power 665). Combat logs
    /// (7Zmfx9gq6HjvThzc fight 2): 7 applications of 1003139 of 60 s from ability 1082, against 8 casts of it.
    /// </summary>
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
