namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheStag : ProtectiveEnchant
{
    public const int TankBuffEffectId = 2862;

    public const int BuffEffectId = 2863;

    public const double TankIncomingDamageMultiplier = 0.88;

    public const double TankBuffDuration = 8.0;

    public const double IncomingDamageMultiplier = 0.8;

    public static readonly AuraDef TankBuff = AuraDef.Tuned(t => AuraDef.Effect("The Stag's Instinct", TankBuffEffectId,
        t.Of<Tuning>().TankBuffDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().TankIncomingDamageMultiplier)));

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("The Stag's Instinct", BuffEffectId,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomingDamageMultiplier)));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (TriggerAbilityIdOf(hero.Record.Id) is not { } triggerId) return;
        if (hero.Record.Role == Role.Tank)
        {
            hero.OnCastCompleted += (ability, _, now) =>
            {
                if (ability.Id == triggerId) hero.Auras.Apply(TankBuff, now);
            };
            return;
        }
        TriggerAuraWatch.Bind(hero, triggerId, Buff);
    }
}
