namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheLake : ProtectiveEnchant
{
    public const int EffectId = 2853;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Add(StatType.Avoidance, t.Of<Tuning>().AdditionalReduction)));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);
}
