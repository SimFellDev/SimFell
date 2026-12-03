namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheStag : ProtectiveEnchant
{
    public const int TankBuffEffectId = 2862;

    public const int BuffEffectId = 2863;

    public const double TankIncomingDamageMultiplier = 0.88;

    public const double TankBuffDuration = 8.0;

    public const double IncomingDamageMultiplier = 0.8;

    public static readonly AuraDef TankBuff = AuraDef.Effect("The Stag's Instinct", TankBuffEffectId, TankBuffDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, TankIncomingDamageMultiplier));

    public static readonly AuraDef Buff = AuraDef.Effect("The Stag's Instinct", BuffEffectId,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, IncomingDamageMultiplier));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;
}
