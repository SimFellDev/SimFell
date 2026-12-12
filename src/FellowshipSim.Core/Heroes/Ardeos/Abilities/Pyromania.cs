namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class Pyromania : ArdeosAbility
{
    public static readonly ProcKey TargetProcKey = ProcKey.Of("pyromania_target");

    public Pyromania(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    private EngulfingFlamesDot? _dot;

    public override void Connect() => _dot = Ardeos.GetAbility<EngulfingFlames>()?.Dot;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (_dot == null) return;
        var dots = Ardeos.Dots;
        if (target != null) dots.Apply(ctx, _dot, target);
        _others.Clear();
        foreach (var enemy in ctx.ActiveEnemiesExcept(target))
        {
            var at = _others.Count;
            while (at > 0 && Before(dots, enemy, _others[at - 1])) at--;
            _others.Insert(at, enemy);
        }
        var chosen = 0;
        foreach (var enemy in _others)
        {
            if (chosen == Constants.MaxNumSpreads) break;
            if (!ctx.Outcomes.RollProc(TargetProcKey, 1.0, ctx, enemy)) continue;
            dots.Apply(ctx, _dot, enemy);
            chosen++;
        }
    }

    private readonly List<EnemyTarget> _others = new();

    private bool Before(DotTracker dots, EnemyTarget first, EnemyTarget second)
    {
        var firstHas = dots.Has(first, _dot!);
        var secondHas = dots.Has(second, _dot!);
        return firstHas != secondHas ? !firstHas : first.CurrentHealth.CompareTo(second.CurrentHealth) > 0;
    }
}
