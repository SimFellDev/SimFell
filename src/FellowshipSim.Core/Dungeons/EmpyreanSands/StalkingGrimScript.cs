namespace FellowshipSim.Core.Dungeons.EmpyreanSands;

/// <summary>
/// Stalking Grim (creature 332, in Empyrean Sands, Ruins of Regath, Xul and Scryer's Peak): its passive Blood Scent (ability
/// 2186, radius 3000) gives it a stack of effect 3045 as an enemy near it dies, each stack
/// <see cref="BloodScentDamageScalePerStack"/> of damage. The slot is <c>Passive</c>, so no slot casts it. The enemies near it
/// are the enemies in combat with it; the script reads them each <see cref="EnemyRun.HealthPollSeconds"/>. The effect's
/// <c>Haste</c> modifier (<c>Multiplicitive</c> 1.1 a stack) is left out: with it the sim's Attack casts 24.22 times a minute
/// against the logs' 20.01 over the 7 Empyrean Sands files, and 19.70 without it.
/// </summary>
public sealed class StalkingGrimScript : CreatureScript
{
    /// <summary>
    /// Effect 3045 Blood Scent, modifier <c>DamageScale</c> <c>Multiplicitive</c> 1.1 a stack (100 at most): 1 + 0.1 a stack.
    /// Logs: a stack on the Grim at each death of an enemy in combat with it (d1LvbCpBWXRM8Hcm fight 14: Lost Soul at 114.413 s,
    /// the stack at 114.414 s; Acolyte of Sinnari at 120.624 s, the stack at 120.624 s; WcTBrQNX46m9axqP fight 12: Stalking
    /// Grim 3 with 5 deaths in its time and 6 stacks).
    /// </summary>
    public const double BloodScentDamageScalePerStack = 0.1;

    /// <summary>Effect 3045's most stacks.</summary>
    public const int BloodScentMaxStacks = 100;

    private readonly HashSet<EnemyTarget> _alive = [];
    private int _stacks, _scaleIndex = -1;

    public override int CreatureId => StalkingGrimGameCreature.ID;

    public override void Begin(EnemyRun run) => Poll(run);

    // Each enemy in combat with the Grim that died since the last read is a stack.
    private void Poll(EnemyRun run)
    {
        foreach (var enemy in _alive.Where(e => e.HasDied || e.IsSleeping).ToList())
        {
            _alive.Remove(enemy);
            if (enemy.HasDied) Stack(run);
        }
        foreach (var enemy in run.Context.ActiveEnemies)
        {
            if (enemy != run.Enemy && !enemy.HasDied) _alive.Add(enemy);
        }
        run.After(EnemyRun.HealthPollSeconds, Poll);
    }

    private void Stack(EnemyRun run)
    {
        if (_stacks >= BloodScentMaxStacks) return;
        _stacks++;
        var scales = run.Enemy.DamageScales;
        double scale = 1 + BloodScentDamageScalePerStack * _stacks;
        if (_scaleIndex < 0)
        {
            _scaleIndex = scales.Count;
            scales.Add(scale);
        }
        else scales[_scaleIndex] = scale;
    }
}
