namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

/// <summary>
/// Ability 1860: "Heal target ally for (752% of Strength) health. When you have a charge of Swift Reprieval or Omega
/// Reprieval your Brilliant Flare turns into Brilliant Flash." Cast time 1.5s (hasted), 132 Mana. It heals one living party
/// member (the hero when the cast names none) for <c>Constants.HealStrengthCoefficient</c> × Strength through <see cref="Ability.Heal"/>:
/// effect 2573 <c>GE_Sune_CastedSingleTargetHeal_Heal</c>, execution <c>CRStrengthHealCalculation</c>, preset
/// <c>HeroMagicalDirect</c>. Combat logs: a non-crit heal with no aura of a Strength, Expertise or HealScale modifier on Xavian
/// is 7.52 × Strength × (1 + Expertise) within the spread (b649dhNptyW132Tm fight 5, qrdKLXWa4yR81gHk fight 2;
/// <c>BrilliantFlareLogTests</c>).
/// </summary>
public partial class BrilliantFlare : XavianAbility
{
    /// <summary>Raised as the cast resolves (Sun's Verdict).</summary>
    public event Action<SimulationContext>? Flared;

    public BrilliantFlare(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        var now = ctx.CurrentTime;
        if (Xavian.SwiftReprievals(now) > 0 || Xavian.Auras.HasAura(OmegaReprieval.Buff, now))
        {
            reason = explain ? $"{Name} is Brilliant Flash while Swift Reprieval or Omega Reprieval is held" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        Heal(ctx, CastTargetMember(ctx), Constants.HealStrengthCoefficient);
        Flared?.Invoke(ctx);
    }
}
