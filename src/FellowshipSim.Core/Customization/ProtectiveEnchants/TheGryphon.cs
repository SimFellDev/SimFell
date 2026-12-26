namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheGryphon : ProtectiveEnchant
{
    public const int EffectId = 2851;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Add(StatType.MagicDamageReduction, t.Of<Tuning>().AdditionalReduction)));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);
}
