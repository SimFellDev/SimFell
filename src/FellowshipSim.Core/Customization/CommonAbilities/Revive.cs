namespace FellowshipSim.Core.Customization.CommonAbilities;

/// <summary>
/// Ability 22 (a relic ability): "Revive target dead ally. Can be used in combat." The cast time is hasted;
/// the cast time and cooldown are in the game data. No damage. UNVERIFIED: whether it starts the global cooldown.
/// </summary>
public class Revive : Ability
{
    public const int AbilityId = 22;
    public const string AbilityName = "Revive";
    public const double CastTimeSeconds = 2.0;
    public const double CooldownSeconds = 300.0;

    /// <summary>
    /// The share of max health the revived ally is back at (<see cref="SimulationContext.Revive"/>): effect 162, Health
    /// Override of the target's MaxHealth, row <c>RelicPower.CastedSingleTargetRevive.ReviveHealthFrac</c>. Combat logs:
    /// 0.4000 at the target's next event after each of the 73 resurrect events in data/fights (1cAfr4DvZKzMqV76 fight 10,
    /// 10706 of 26765; 1p7AXmHfwV9CYMxR fight 30, 9726 of 24317).
    /// </summary>
    public const double HealthShare = 0.4;

    public Revive(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Relic)
    {
        CastTime = SimTime.FromSeconds(CastTimeSeconds);
        SetCooldown(CooldownSeconds);
        TargetKind = AbilityTargetKind.DeadMember;
    }

    /// <summary>The cast's dead member is back at <see cref="HealthShare"/> of its max health, and the cooldown starts.</summary>
    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (ctx.Revive(CastTargetMember(ctx), HealthShare)) TriggerCooldown(ctx);
    }
}
