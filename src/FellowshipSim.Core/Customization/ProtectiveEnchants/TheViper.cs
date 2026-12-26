namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheViper : ProtectiveEnchant
{
    public const int BuffEffectId = 2861;

    public const int HealEffectId = 2860;

    public const double DamageHealShare = 0.3;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("The Viper's Strike", BuffEffectId,
        t.Of<Tuning>().ProtectiveEnchantDuration));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (TriggerAbilityIdOf(hero.Record.Id) is not { } triggerId) return;
        var heal = new Heal(hero);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability.Id == triggerId) hero.Auras.Apply(Buff, now);
        };
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.Amount <= 0 || hit.SimContext is not { } ctx || !hero.Auras.HasAura(Buff, hit.Timestamp)) return;
            heal.HealAmount(ctx, ctx.HeroMember, Tuned.DamageHealShare * hit.Amount, notReflectable: true);
        };
    }

    private sealed class Heal(Hero owner) : Ability(owner, LogIds.Effect(HealEffectId), "The Viper's Strike")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
