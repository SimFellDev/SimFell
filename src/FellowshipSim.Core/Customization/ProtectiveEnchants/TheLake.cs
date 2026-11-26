namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 56: "You take 20% reduced Area of Effect damage." Its effect 2853 "The Lake" is infinite, with the
/// modifier Avoidance Additive 0.2 (codex records of protective enchant 56 and effect 2853, build 26320967). The hero
/// has it as a passive aura, and the damage-taken formula applies Avoidance to a hit with the Avoidance flag.
/// UNVERIFIED: no log has confirmed the value (WP14 and WP15's measures).
/// </summary>
public partial class TheLake : ProtectiveEnchant
{
    public const int EffectId = 2853;

    public static readonly AuraDef Buff = AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Add(StatType.Avoidance, Constants.AdditionalReduction));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);
}
