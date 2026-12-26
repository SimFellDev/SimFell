namespace FellowshipSim.Core.Customization.RelicPassives;

public partial class GildedBroach : RelicPassive
{
    public const int BuffEffectId = 3274;

    public const int HealEffectId = 3272;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(RelicPassiveName, BuffEffectId,
        modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, t.Of<Tuning>().PowerScaler)));

    public override int Id => RelicPassiveId;
    public override string Name => RelicPassiveName;
    public override IReadOnlyList<RelicItem> Items => RelicPassiveItems;

    public static readonly AuraDef HealCooldown = AuraDef.Tuned(t => AuraDef.Internal("Gilded Broach cooldown",
        t.Of<Tuning>().RelicPassiveCooldown));

    public override void Bind(Hero hero)
    {
        hero.PassiveAuras.Add(Buff);
        hero.OnHealthChanged += (before, ctx) =>
        {
            if (hero.FollowsLog) return;
            var health = ctx.HeroMember.Health;
            if (health.IsDead || health.Current >= before || health.Max <= 0) return;
            if (before / health.Max < Tuned.HealthThreshold || health.Current / health.Max >= Tuned.HealthThreshold) return;
            var now = ctx.CurrentTime;
            if (hero.Auras.HasAura(HealCooldown, now)) return;
            hero.Auras.Apply(HealCooldown, now);
            MaxHealthHeal.Instant(ctx, hero, Tuned.HealMaxHealthFraction);
        };
    }
}
