namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 54: "Your Magic Damage Reduction is increased by 10%." Its effect 2851 "The Shadow" is infinite,
/// with the modifier MagicDamageReduction Additive 0.1 (codex records of protective enchant 54 and effect 2851, build
/// 26320967). The hero has it as a passive aura. UNVERIFIED: no log has confirmed the value (WP14 and WP15's measures).
/// </summary>
public partial class TheShadow : ProtectiveEnchant
{
    public const int EffectId = 2851;

    public static readonly AuraDef Buff = AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Add(StatType.MagicDamageReduction, Constants.PerkPassiveIncreasedIncomingMagicDamageAdditionalReduction));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);
}
