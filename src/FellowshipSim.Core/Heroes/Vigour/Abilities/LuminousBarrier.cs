namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class LuminousBarrier : RuneAbility
{
    public const int AbsorbEffectId = 1321;
    public static int AbsorbLogId => LogIds.Effect(AbsorbEffectId);

    public const double ConsumptionScaler = 0.5;

    public const int ResidualEffectId = 2838;
    public const double ResidualSeconds = 15.0;
    public const double ResidualDamageTaken = 0.95;
    public static readonly AuraDef Residual = AuraDef.Tuned(t => AuraDef.Effect("Residual Luminosity", ResidualEffectId, t.Of<Tuning>().ResidualSeconds,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().ResidualDamageTaken)));

    public double DurationMultiplier { get; set; } = 1.0;

    public double DurationSeconds => Tuned.AbilityDuration * DurationMultiplier;

    protected override double SingleRunes => Tuned.ResourceFractionCost;

    protected override double GrandDesignRunes => Tuned.ChargeUpMultipleCost;

    protected override double GrandDesignPower => Tuned.ChargeUpMultipleDamageMultiplier;

    public LuminousBarrier(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown, Tunings.Of<Tuning>().BaselineChargeCount, scalesWithHaste: true);
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public void SetCharges(int charges) => ChangeCooldown(addedCharges: charges - DefaultCharges, scalesWithHaste: true);

    public double ShieldAmount(SimulationContext ctx, double power)
    {
        var now = ctx.CurrentTime;
        return Tuned.AbsorbIntellectCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now)) * power * Owner.AbilityHealMultiplier(this, now);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var grandDesign = GrandDesignNow(ctx);
        var members = CastMembers(ctx, AbsorbLogId);
        PayRunes(ctx, grandDesign);
        var amount = ShieldAmount(ctx, Power(ctx, grandDesign));
        foreach (var member in members) Shield(ctx, member, amount);
    }

    public Absorb? Shield(SimulationContext ctx, PartyMember member, double amount)
    {
        var now = ctx.CurrentTime;
        var old = member.Absorbs.FirstOrDefault(a => ReferenceEquals(a.Caster, Owner) && a.EffectId == AbsorbEffectId && a.IsActive(now));
        var absorb = ctx.ApplyAbsorb(member, Owner, AbsorbEffectId, amount, DurationSeconds, Tuned.ConsumptionScaler, this);
        if (absorb == null) return null;
        if (old != null) member.Actor.Auras.Apply(Residual, now);
        ScheduleEnd(ctx, member, absorb);
        return absorb;
    }

    private void ScheduleEnd(SimulationContext ctx, PartyMember member, Absorb absorb) =>
        ctx.ScheduleAt(absorb.EndTime, c =>
        {
            if (absorb.EndTime > c.CurrentTime || member.Health.IsDead || absorb.Amount <= 0 || !member.Absorbs.Contains(absorb)) return;
            member.Actor.Auras.Apply(Residual, c.CurrentTime);
        }, "Luminous Barrier ends");

    public void Extend(SimulationContext ctx, double seconds)
    {
        var now = ctx.CurrentTime;
        foreach (var member in ctx.Party)
        {
            foreach (var absorb in member.Absorbs)
            {
                if (!ReferenceEquals(absorb.Caster, Owner) || absorb.EffectId != AbsorbEffectId || !absorb.IsActive(now)) continue;
                var left = (absorb.EndTime - now).TotalSeconds;
                var end = now + SimTime.FromSeconds(Math.Min(left + seconds, DurationSeconds));
                if (end <= absorb.EndTime) continue;
                absorb.EndTime = end;
                ScheduleEnd(ctx, member, absorb);
            }
        }
    }

    public override void Connect()
    {
        Owner.OnAbsorbed += (absorb, member, amount, ctx) =>
        {
            if (absorb.EffectId != AbsorbEffectId || absorb.Amount > 0) return;
            member.Actor.Auras.Apply(Residual, ctx.CurrentTime);
        };
    }
}
