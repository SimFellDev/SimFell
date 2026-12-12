namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class LunarlightMark : ElarionAbility
{
    public const int ExtraTargets = 11;
    public const int DebuffEffectId = 1876;

    public static readonly ProcKey TargetProcKey = ProcKey.Of("lunarlight_mark_target");

    public static readonly AuraDef Debuff = AuraDef.Effect("Lunarlight Mark", DebuffEffectId, AbilityDuration, Constants.MaxStacks);

    public event Action<SimulationContext>? Cast;

    public LunarlightMark(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public static void Mark(SimulationContext ctx, EnemyTarget enemy, int stacks) =>
        enemy.Auras.Apply(Debuff, ctx.CurrentTime, stacks: stacks);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target != null) Mark(ctx, target, Constants.StacksApplied);
        var chosen = 0;
        foreach (var enemy in ctx.ActiveEnemiesExcept(target))
        {
            if (chosen == ExtraTargets) break;
            if (!ctx.Outcomes.RollProc(TargetProcKey, 1.0, ctx, enemy)) continue;
            Mark(ctx, enemy, Constants.StacksApplied);
            chosen++;
        }
        Cast?.Invoke(ctx);
    }
}
