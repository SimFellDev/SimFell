namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 112: "Heal target ally for (1652.4% of Intellect)." Cast 2 s (hasted), 88 Mana. Under Avatar of Light it costs
/// half and is instant. The 24 Vigour slices of the patch have no cast of it.
/// </summary>
public partial class GreaterHeal : VigourAbility
{
    /// <summary>Seconds off the cast (Alacritous Healing).</summary>
    public double CastTimeReduction { get; set; }

    public GreaterHeal(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (Vigour.Auras.HasAura(AvatarOfLight.Buff, now)) return SimTime.Zero;
        double seconds = Math.Max(0.0, AbilityCastTime - CastTimeReduction);
        return SimTime.FromSeconds(seconds / (1.0 + Owner.GetHaste(now)));
    }

    /// <summary>Half the Mana under Avatar of Light (<c>HealCostMultiplier</c> 0.5 of ability 1000).</summary>
    public override double ManaCostNow(SimulationContext ctx) =>
        Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) ? ManaCost * AvatarOfLight.Constants.HealCostMultiplier : ManaCost;

    /// <summary>True while a free Greater Heal of a talent resolves: Rune of Renewal does not echo it.</summary>
    public bool FreeHealing { get; private set; }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        Heal(ctx, CastTargetMember(ctx), Constants.IntellectCoefficient);
    }

    /// <summary>
    /// A free Greater Heal of <paramref name="efficiency"/> on the living member with the least health share (Master of
    /// Triage, Dawn Strider: "preferring the player with lowest health"; "The additional heals ... do not trigger Rune of
    /// Renewal healing").
    /// </summary>
    public void FreeHeal(SimulationContext ctx, double efficiency)
    {
        var member = PartyTargets.LeastHealth(ctx);
        if (member == null) return;
        FreeHealing = true;
        try
        {
            Heal(ctx, member, Constants.IntellectCoefficient * efficiency);
        }
        finally
        {
            FreeHealing = false;
        }
    }
}
