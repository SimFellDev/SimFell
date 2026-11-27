namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 996: "Apply a shield to target ally that absorbs up to (1212.8% of Intellect) damage. Luminous Barrier lasts for up
/// to 12 seconds. Damage absorbed by Luminous Barrier is reduced by 50%. RESIDUAL LUMINOSITY: When Luminous Barrier expires or
/// is removed from a player, they gain Residual Luminosity for 15 seconds, reducing all damage taken by 5%." Cast 1.2 s
/// (hasted), cooldown 20 s, 1 Radiant Rune; a Grand Design shields up to 4 members (<see cref="RuneAbility"/>).
/// </summary>
public partial class LuminousBarrier : RuneAbility
{
    /// <summary>Effect 1321 "Luminous Barrier": the absorb, logged as 1001321.</summary>
    public const int AbsorbEffectId = 1321;
    public static int AbsorbLogId => LogIds.Effect(AbsorbEffectId);

    /// <summary>"Damage absorbed by Luminous Barrier is reduced by 50%" (placeholder <c>LuminousDmgRed</c> 0.5 of ability 996).</summary>
    public const double ConsumptionScaler = 0.5;

    /// <summary>Effect 2838 "Residual Luminosity": damage taken × 0.95 for 15 seconds (ability 996's tooltip).</summary>
    public const int ResidualEffectId = 2838;
    public const double ResidualSeconds = 15.0;
    public const double ResidualDamageTaken = 0.95;
    public static readonly AuraDef Residual = AuraDef.Effect("Residual Luminosity", ResidualEffectId, ResidualSeconds,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, ResidualDamageTaken));

    /// <summary>Multiplier on the shield's duration (Runic Revelations).</summary>
    public double DurationMultiplier { get; set; } = 1.0;

    public double DurationSeconds => AbilityDuration * DurationMultiplier;

    public LuminousBarrier(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        // The record's cooldownDurationScalesOff lists Haste (GE_Shared_Cooldown_HasteScale).
        SetCooldown(AbilityCooldown, Constants.BaselineChargeCount, scalesWithHaste: true);
        TargetKind = AbilityTargetKind.LivingMember;
    }

    /// <summary>Sacred Barrier: 2 charges, recharging with Cooldown Acceleration equal to the hero's Haste.</summary>
    public void SetCharges(int charges) => SetCooldown(AbilityCooldown, charges, scalesWithHaste: true);

    /// <summary>The shield of one member before the member's terms: 12.128 × Intellect × (1 + Expertise) × the cast's power.</summary>
    public double ShieldAmount(SimulationContext ctx, double power)
    {
        var now = ctx.CurrentTime;
        return Constants.AbsorbIntellectCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now)) * power;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        bool grandDesign = GrandDesignNow(ctx);
        var members = CastMembers(ctx, AbsorbLogId);
        PayRunes(ctx, grandDesign);
        double amount = ShieldAmount(ctx, Power(ctx, grandDesign));
        foreach (var member in members) Shield(ctx, member, amount);
    }

    /// <summary>
    /// Shields <paramref name="member"/> with <paramref name="amount"/>, in place of the hero's shield on it. Residual
    /// Luminosity follows the shield it replaces, the shield's end, and its use in full.
    /// </summary>
    public Absorb? Shield(SimulationContext ctx, PartyMember member, double amount)
    {
        var now = ctx.CurrentTime;
        var old = member.Absorbs.FirstOrDefault(a => ReferenceEquals(a.Caster, Owner) && a.EffectId == AbsorbEffectId && a.IsActive(now));
        var absorb = ctx.ApplyAbsorb(member, Owner, AbsorbEffectId, amount, DurationSeconds, ConsumptionScaler, this);
        if (absorb == null) return null;
        if (old != null) member.Actor.Auras.Apply(Residual, now);
        ctx.ScheduleAt(absorb.EndTime, c =>
        {
            // The shield still on the member at its end expires; one used up or replaced already gave its Residual Luminosity.
            if (member.Health.IsDead || absorb.Amount <= 0 || !member.Absorbs.Contains(absorb)) return;
            member.Actor.Auras.Apply(Residual, c.CurrentTime);
        }, "Luminous Barrier ends");
        return absorb;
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
