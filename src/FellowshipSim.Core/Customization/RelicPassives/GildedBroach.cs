namespace FellowshipSim.Core.Customization.RelicPassives;

/// <summary>
/// Relic passive 782 (Orb of Sanguine Restoration): "When dipping below a health threshold, you are instantly healed for a
/// share of your maximum health. This can occur once per cooldown." The heal is defensive. The passive also grants effect
/// 3274, a Main Stat multiplier (game data: <see cref="Constants.PowerScaler"/>, Strength, Agility and Intellect MultiplyCompound),
/// which the tooltip leaves out (per the user; combat logs: kzGvHPF1n8RqLw2f fight 3, Tariq's Strength is above the gear's
/// and bonuses').
/// </summary>
public partial class GildedBroach : RelicPassive
{
    public const int BuffEffectId = 3274;

    /// <summary>
    /// The heal: effect 3272 "Torment of Bael'Aurum", <c>EffectType.Healing</c>, applied by relic passive 782 (game data, build
    /// 26320967). Combat logs: 46 heal events of log ID 1003272 in 27 of the 285 per-player raw fight files.
    /// </summary>
    public const int HealEffectId = 3272;

    public static readonly AuraDef Buff = AuraDef.Effect(RelicPassiveName, BuffEffectId,
        modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, Constants.PowerScaler));

    public override int Id => RelicPassiveId;
    public override string Name => RelicPassiveName;
    public override IReadOnlyList<RelicItem> Items => RelicPassiveItems;

    /// <summary>The marker of the heal's lockout, on the hero from the heal: <see cref="RelicPassiveCooldown"/> seconds (relic passive 782 <c>cooldown</c>).</summary>
    public static readonly AuraDef HealCooldown = AuraDef.Internal("Gilded Broach cooldown", RelicPassiveCooldown);

    /// <summary>
    /// "When dipping below 20% Health, you are instantly healed for 40% of your maximum health. This can occur once every 180
    /// seconds." A loss that takes the hero's health from <see cref="Constants.HealthThreshold"/> of its max or more to under it
    /// heals <see cref="Constants.HealMaxHealthFraction"/> of its max health (<see cref="MaxHealthHeal.Instant"/>), with the lockout
    /// off. A replay takes the heal from the log (<see cref="Hero.FollowsLog"/>, effect <see cref="HealEffectId"/>). UNVERIFIED: a hit
    /// that would kill the hero is not saved by it.
    /// </summary>
    public override void Bind(Hero hero)
    {
        hero.PassiveAuras.Add(Buff);
        hero.OnHealthChanged += (before, ctx) =>
        {
            // A replay takes the heal from the log (Hero.FollowsLog); the lockout of its own would move the hero's aura expiries.
            if (hero.FollowsLog) return;
            var health = ctx.HeroMember.Health;
            if (health.IsDead || health.Current >= before || health.Max <= 0) return;
            if (before / health.Max < Constants.HealthThreshold || health.Current / health.Max >= Constants.HealthThreshold) return;
            var now = ctx.CurrentTime;
            if (hero.Auras.HasAura(HealCooldown, now)) return;
            hero.Auras.Apply(HealCooldown, now);
            MaxHealthHeal.Instant(ctx, hero, Constants.HealMaxHealthFraction);
        };
    }
}
