namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 109: "Within a cone in front of you, allies are healed for (293.1% of Intellect) and enemies take (293.1% of
/// Intellect) magic damage. When Radiant Blast deals damage to any number of enemies, it generates 30% of a Radiant Rune."
/// Instant, cooldown 10 s, 37 Mana. The cone's members are an area heal (<see cref="Ability.HealArea"/>) of
/// <see cref="MembersHealed"/>; its enemies are every enemy in combat.
/// </summary>
public partial class RadiantBlast : VigourAbility
{
    /// <summary>
    /// The mean count of members a cast heals. Combat logs: 3.071 over the 3,451 casts of the 24 Vigour slices of the patch
    /// (1, 2, 3 and 4 members: 95, 662, 1,592, 1,101), 3.274 in 1cAfr4DvZKzMqV76 fight 10 and 3.000 in D1fBhVPkwYKXWbpr fight
    /// 1, each in the cast's server frame (<c>data/research/tank-healer/wp15-vigour/members.txt</c>).
    /// </summary>
    public const double MembersHealed = 3.071;

    /// <summary>Raised as a cast resolves (Enlightened Soul, Divine Light, Beacon in the Dark).</summary>
    public event Action<SimulationContext>? Blasted;

    /// <summary>Extra crit chance of the next cast (Beacon in the Dark), used up by it.</summary>
    public double NextCastCritBonus { get; set; }

    public RadiantBlast(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamageIntellectCoefficient;
        // The record's cooldownDurationScalesOff lists Haste: the cooldown is divided by Haste as it starts (GE_Shared_Cooldown_HasteScale).
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = AbilityCost;
        AoeTargetThreshold = Constants.TargetCountThreshold;
    }

    /// <summary>No cooldown under Avatar of Light.</summary>
    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) && Vigour.ManaHeld >= ManaCostNow(ctx))
        {
            reason = null;
            return true;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        bool avatar = Vigour.Auras.HasAura(AvatarOfLight.Buff, now);
        if (!avatar) TriggerCooldown(ctx);
        PayMana(ctx);
        double critBonus = NextCastCritBonus;
        NextCastCritBonus = 0.0;
        double saved = CritChanceBonus;
        CritChanceBonus += critBonus;
        try
        {
            HealArea(ctx, Constants.HealIntellectCoefficient, MembersHealed);
            var enemies = ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies : target is { IsSleeping: false } ? [target] : [];
            double dealt = enemies.Count == 0 ? 0.0 : DealAoeDamage(ctx, enemies, avatar ? AvatarOfLight.Constants.DamageMultiplier : 1.0, extraCritChance: 0.0);
            if (dealt > 0) Vigour.GainRunes(Constants.RuneResourceGeneration, ctx);
        }
        finally
        {
            CritChanceBonus = saved;
        }
        Blasted?.Invoke(ctx);
    }
}
