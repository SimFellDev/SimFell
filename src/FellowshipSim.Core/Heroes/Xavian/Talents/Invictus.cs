using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class Invictus : Talent
{
    public const int DamageEffectId = 2721;

    public static readonly AuraDef Armor = AuraDef.Tuned(t => AuraDef.Internal("Invictus: Armor", t.Of<SolarShield.Tuning>().BuffDuration));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        var burst = new SolarBurst(xavian);
        var armor = hero.Tunings.Aura(Armor);
        xavian.SolarShield.Shielded += burst.Strike;
        xavian.SolarShield.Shielded += (ctx, _) =>
        {
            var now = ctx.CurrentTime;
            var scaler = Tuned.SecondaryStatBoostsExpertiseExpertiseToArmorMultiplierScaler * (1.0 + hero.Expertise(now));
            hero.Auras.Apply(armor.WithModifiers(StatModifier.More(StatType.Armor, scaler)), now);
        };
        xavian.SolarShield.UsedUp += ctx => hero.Auras.Remove(Armor, ctx.CurrentTime);
        hero.CooldownRecoveryBonuses.Add(now =>
            hero.Auras.HasAura(SolarShield.Buff, now) ? Tuned.SecondaryStatBoostsHasteHasteToCooldownRecoveryScaler * hero.GetHaste(now) : 0.0);
        hero.CooldownAccelerationAuraIds.Add(SolarShield.Buff.Id);
        hero.OnSpiritRefund += (_, _, ctx) =>
            hero.ReduceCooldown<SolarShield>(SimTime.FromSeconds(Tuned.SecondaryStatBoostsSpiritSpiritRefundCooldownReduction), ctx.CurrentTime);
    }

    private sealed class SolarBurst : Ability
    {
        private double _absorb;

        private Tuning Tuned => field ??= Owner.Tunings.Of<Tuning>();

        public SolarBurst(Xavian owner) : base(owner, LogIds.Effect(DamageEffectId), TalentName)
        {
            ScalesWithExpertise = false;
        }

        public override bool DealsOwnDamage => true;

        public void Strike(SimulationContext ctx, double absorb)
        {
            if (ctx.ActiveEnemies.Count == 0) return;
            _absorb = absorb;
            var struck = ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemies, ctx);
            var falloff = struck.Count > Tuned.SecondaryStatBoostsCritChanceCritChanceToDamageOnCommitTargetCountThreshold
                ? Math.Sqrt((double)Tuned.SecondaryStatBoostsCritChanceCritChanceToDamageOnCommitTargetCountThreshold / struck.Count)
                : 1.0;
            for (var i = 0; i < struck.Count; i++) DealDamage(ctx, struck[i], falloff, forcedCrit: false);
        }

        public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
        {
            var now = ctx.CurrentTime;
            return _absorb * Tuned.SecondaryStatBoostsCritChanceCritChanceToDamageOnCommit * Owner.CritChance(now)
                   * (1.0 + Owner.Expertise(now))
                   * DamageScaleFor(ctx)
                   * Owner.DamageMultiplierAgainst(target, now)
                   * Owner.AbilityDamageMultiplier(this, now)
                   * DamageMultiplier
                   * damageMultiplier;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
