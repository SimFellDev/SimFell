namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1864: "Instantly teleport forward a short distance and gain 20% Movement Speed for 4 seconds. Can be used during
/// Global Cooldown and while casting or channeling." 15 s cooldown. The engine has no movement: the cast sets its cooldown
/// and the buff, effect 3151.
/// </summary>
public partial class TimeSkip : AeonaAbility
{
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, 3151, Constants.BuffDuration);

    public TimeSkip(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
