namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 56: "You take 20% reduced Area of Effect damage." Its effect 2853 "The Lake" is infinite, with the
/// modifier Avoidance Additive 0.2 (codex records of protective enchant 56 and effect 2853, build 26320967). The hero
/// has it as a passive aura, and the damage-taken formula applies Avoidance to a hit with the Avoidance flag. Combat logs:
/// Arcane Volley's direct hits (ability 749, preset EnemyMagicalArea) on the Vigour, Sylvie and Aeona slices with The Lake,
/// 93 hits at a median of 1.000 of the log with the 0.2 (Vigour Prvc4XmbdHBaVRKy fight 12 and VTghN4MvYn73PW9k fight 1
/// among them), and the log's direct hit over its DoT tick at 0.800 with The Lake and 1.000 without it
/// (<c>DamageTakenPresetLogTests</c>; data/research/tank-healer/volley-rows/answer.md).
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
