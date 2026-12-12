namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class FireFrogs : ArdeosAbility
{
    public const int BaseAttacksPerFrog = 3;
    public const double FirstAttackSeconds = 1.7;
    public const double FrogStaggerSeconds = 0.15;
    public const double AttackIntervalSeconds = 20.0 / 30.0;

    public static readonly ProcKey ConjuredProcKey = ProcKey.Of("fire_frogs_conjured");

    public static readonly ProcKey ToadProcKey = ProcKey.Of("fire_toad");

    public FireFrogAttack Attack { get; }

    public int Frogs { get; set; } = Constants.FireFrogAbilityNumFrogs;

    public int AttacksPerFrog { get; set; } = BaseAttacksPerFrog;

    public double ToadChance { get; set; }

    public int ToadsPerCast { get; set; }

    public Action<SimulationContext, EnemyTarget>? ToadExplosion { get; set; }

    private SimulationContext? _fight;

    public FireFrogs(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        SetCooldown(AbilityCooldown);
        Attack = new FireFrogAttack(owner);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        for (var frog = 0; frog < Frogs; frog++) ctx.Outcomes.RollProc(ConjuredProcKey, 1.0, ctx);
        Spawn(ctx, Frogs, FirstAttackSeconds);
        for (var toad = 0; toad < ToadsPerCast; toad++) ScheduleToad(ctx, FirstAttackSeconds + (Frogs + toad) * FrogStaggerSeconds);
    }

    public void Spawn(SimulationContext ctx, int frogs, double firstAttackSeconds)
    {
        _fight = ctx;
        for (var frog = 0; frog < frogs; frog++)
        {
            if (ToadChance > 0 && ctx.Outcomes.RollProc(ToadProcKey, ToadChance, ctx))
            {
                ScheduleToad(ctx, firstAttackSeconds + frog * FrogStaggerSeconds);
                continue;
            }
            for (var attack = 0; attack < AttacksPerFrog; attack++)
            {
                var delay = firstAttackSeconds + frog * FrogStaggerSeconds + attack * AttackIntervalSeconds;
                ctx.Schedule(SimTime.FromSeconds(delay), Leap, AbilityName);
            }
        }
    }

    private void Leap(SimulationContext ctx)
    {
        if (_fight != ctx) return;
        var enemy = ctx.Outcomes.ChooseTarget(Attack.DamageLogId, ctx.ActiveEnemies, ctx);
        if (enemy != null) Attack.DealDamage(ctx, enemy);
    }

    private void ScheduleToad(SimulationContext ctx, double delaySeconds)
    {
        if (ToadExplosion is not { } explode) return;
        _fight = ctx;
        ctx.Schedule(SimTime.FromSeconds(delaySeconds), c =>
        {
            if (_fight != c) return;
            var enemy = c.Outcomes.ChooseTarget(Attack.DamageLogId, c.ActiveEnemies, c);
            if (enemy != null) explode(c, enemy);
        }, AbilityName);
    }

    public void ResetState() => _fight = null;
}
