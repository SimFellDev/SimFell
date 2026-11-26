namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 62: "Your Armor is increased by 25%." Its effect 2852 "The Oak" is infinite, with the modifier Armor
/// Multiplicitive 1.25 (codex records of protective enchant 62 and effect 2852, build 26320967). The hero has it as a
/// passive aura. UNVERIFIED: no log has confirmed the value (WP14 and WP15's measures).
/// </summary>
public partial class TheOak : ProtectiveEnchant
{
    public const int EffectId = 2852;

    public static readonly AuraDef Buff = AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Increased(StatType.Armor, Constants.ArmorMultiplier));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);
}
