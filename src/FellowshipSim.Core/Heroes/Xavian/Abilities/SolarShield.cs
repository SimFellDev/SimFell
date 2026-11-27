namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

/// <summary>
/// Ability 1848: "Instantly shield the target, absorbing up to (2299.8% of Strength) damage. The shield lasts for up to 8
/// seconds. All damage dealt to Solar Shield is reduced by 50%. Can be used during Global Cooldown." Cooldown 15s, its
/// duration scaled by Haste; 182 Mana. The engine casts it on Xavian.
/// </summary>
public partial class SolarShield : XavianAbility
{
    /// <summary>Effect 2551: the shield, 8 seconds.</summary>
    public const int BuffEffectId = 2551;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.BuffDuration);

    /// <summary>Multipliers on the next shield's absorb, read as it is cast (Hallowed Shield).</summary>
    public List<Func<SimulationContext, double>> AbsorbMultipliers { get; } = new();

    /// <summary>Raised as a shield is cast, with its maximum absorb (Invictus, Hallowed Shield, Magic Ward).</summary>
    public event Action<SimulationContext, double>? Shielded;

    public SolarShield(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = AbilityCost;
        IgnoresGcd = true;
    }

    /// <summary>
    /// The shield's maximum absorb at <paramref name="ctx"/>'s time, with its absorb multipliers. The absorb scales with
    /// Expertise.
    /// </summary>
    public double MaxAbsorb(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        double absorb = Constants.AbsorbStrengthCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now));
        foreach (var multiplier in AbsorbMultipliers) absorb *= multiplier(ctx);
        return absorb;
    }

    /// <summary>
    /// Shares of the applied absorb added to the shield after its application (Hallowed Shield's stacks). Game data:
    /// Solar Shield's graph adds them after the absorb is applied (ubergraph 1021 to 1371), so the log's applied amount has
    /// none of them (NOTES.md).
    /// </summary>
    public List<Func<SimulationContext, double>> AddedShares { get; } = new();

    /// <summary>
    /// The shield's absorb as applied, before <see cref="AddedShares"/>: <see cref="Constants.AbsorbStrengthCoefficient"/> ×
    /// Strength × (1 + Expertise) (<c>CrAddOnAbsorbValue</c> 0x14521BE40). Combat logs: 25 of 27 shields within 1%
    /// (<c>BrilliantFlareLogTests</c>).
    /// </summary>
    public double AppliedAbsorb(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        return Constants.AbsorbStrengthCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        double absorb = MaxAbsorb(ctx);
        double added = 0.0;
        foreach (var share in AddedShares) added += share(ctx);
        Xavian.Auras.Apply(Buff, ctx.CurrentTime);
        // "All damage dealt to Solar Shield is reduced by 50%": the absorb takes a hit's share at the consumption scaler
        // Constants.IncomingDamageMultiplier.
        var applied = ctx.ApplyAbsorb(ctx.HeroMember, Owner, BuffEffectId, AppliedAbsorb(ctx), Constants.BuffDuration,
            Constants.IncomingDamageMultiplier, this);
        if (applied != null) applied.Amount *= 1.0 + added;
        _absorb = applied;
        Shielded?.Invoke(ctx, absorb);
    }

    private Absorb? _absorb;

    public void ResetState() => _absorb = null;

    /// <summary>Raised as a hit uses up the shield's absorb before its end (Invictus's Armor, linked to the absorb).</summary>
    public event Action<SimulationContext>? UsedUp;

    public override void Connect()
    {
        // The shield's effect ends with its absorb: a hit that uses the absorb up ends the buff (combat logs remove 2551 then).
        Owner.OnDamageTaken += (_, _, ctx) =>
        {
            if (_absorb is not { } absorb || absorb.IsActive(ctx.CurrentTime)) return;
            _absorb = null;
            if (absorb.EndTime <= ctx.CurrentTime) return;
            Xavian.Auras.Remove(Buff, ctx.CurrentTime);
            UsedUp?.Invoke(ctx);
        };
    }
}
