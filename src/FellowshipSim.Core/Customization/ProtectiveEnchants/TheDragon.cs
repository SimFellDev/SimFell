namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheDragon : ProtectiveEnchant
{
    public const int AbsorbEffectId = 2854;

    public const int AbilityId = 2074;

    public const double ConsumptionScaler = 0.5;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (hero.PerkRow is not { } row) return;
        var source = new Embrace(hero);
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (ability.Id != row.TriggerAbilityId || hero.SimContext is not { } ctx) return;
            var member = ctx.HeroMember;
            ctx.ApplyAbsorb(member, hero, AbsorbEffectId, row.DragonMaxHealthShare * member.Health.Max, ProtectiveEnchantDuration, ConsumptionScaler, source);
        };
    }

    private sealed class Embrace(Hero owner) : Ability(owner, AbilityId, "The Dragon's Embrace")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
