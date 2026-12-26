namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class LunarlightMark : ElarionAbility
{
    public const int ExtraTargets = 11;
    public const int DebuffEffectId = 1876;

    public static readonly ProcKey TargetProcKey = ProcKey.Of("lunarlight_mark_target");

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect("Lunarlight Mark", DebuffEffectId,
        t.Of<Tuning>().AbilityDuration, t.Of<Tuning>().MaxStacks));

    public event Action<SimulationContext>? Cast;

    public LunarlightMark(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public static void Mark(SimulationContext ctx, EnemyTarget enemy, int stacks)
    {
        if (stacks > 0) enemy.Auras.Apply(Debuff, ctx.CurrentTime, stacks: stacks);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target != null) Mark(ctx, target, Tuned.StacksApplied);
        var chosen = 0;
        foreach (var enemy in ctx.ActiveEnemiesExcept(target))
        {
            if (chosen == Tuned.ExtraTargets) break;
            if (!ctx.Outcomes.RollProc(TargetProcKey, 1.0, ctx, enemy)) continue;
            Mark(ctx, enemy, Tuned.StacksApplied);
            chosen++;
        }
        Cast?.Invoke(ctx);
    }
}
