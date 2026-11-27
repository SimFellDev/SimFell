using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 62: "Your Armor is increased by 25%." Its effect 2852 "The Oak" is infinite, with the modifier Armor
/// Multiplicitive 1.25 (codex records of protective enchant 62 and effect 2852, build 26320967). The hero has it as a
/// passive aura.
/// <para>
/// The build's Armor is the character's, The Oak's 1.25 in it: a combatantinfo's <c>armor</c> is (the gear's Armor +
/// Stoic's Teachings) × 1.25 for every player with The Oak, and the gear's Armor + Stoic's Teachings for every other (combat
/// logs, the 56 whole-fight files: 209 of 224 players exactly, the rest with a further Armor term of their own). The Armor
/// attribute's base is therefore the build's Armor ÷ 1.25, and the aura's 1.25 adds to the other Multiplicitive Armor
/// modifiers: in exact replay the hits with the Armor flag on Meiko with The Oak read the log's at an Armor of the engine's
/// ÷ 1.25 at 0, 1, 2 and 3 stones (2NwV9b6jdhFnzXJk fight 2, 7Zmfx9gq6HjvThzc fight 2, BWFTRPJkz24QLjxM fight 2), and on
/// Meiko without it at the engine's (DYL3Ph6Fkgp8jVbw fight 1, fXyzwGcQkTrLD34R fight 4).
/// </para>
/// </summary>
public partial class TheOak : ProtectiveEnchant
{
    public const int EffectId = 2852;

    public static readonly AuraDef Buff = AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Increased(StatType.Armor, Constants.ArmorMultiplier));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);

    /// <summary>
    /// The Armor attribute's base of <paramref name="build"/>: its Armor, ÷ <see cref="Constants.ArmorMultiplier"/> with The
    /// Oak among its augmentations.
    /// </summary>
    public static double BaseArmor(CharacterBuild build) =>
        build.Augmentations.Any(a => Catalog.CreateAugmentation(a.Id, a.Rank) is TheOak) ? build.Armor / Constants.ArmorMultiplier : build.Armor;
}
