using FellowshipSim.Core.Engine;

namespace FellowshipSim.Core.Dungeons.Affixes;

internal sealed class AffixRun
{
    private readonly Func<AffixSpawn, EnemyTarget?> _spawn;
    private readonly Func<bool> _inCombat, _bossFight;

    internal AffixRun(SimulationContext context, Hero hero, DungeonProfile dungeon, Func<bool> inCombat, Func<bool> bossFight,
        Func<AffixSpawn, EnemyTarget?> spawn)
    {
        Context = context;
        Hero = hero;
        Dungeon = dungeon;
        _inCombat = inCombat;
        _bossFight = bossFight;
        _spawn = spawn;
    }

    public SimulationContext Context { get; }

    public Hero Hero { get; }

    public DungeonProfile Dungeon { get; }

    public bool InCombat => _inCombat();

    public bool BossFight => _bossFight();

    public event Action<SimulationContext>? CombatChanged;

    public event Action<SimulationContext>? BossChanged;

    internal void RaiseBossChanged() => BossChanged?.Invoke(Context);

    public event Action<SimulationContext, EnemyTarget>? EnemyEntered;

    public EnemyTarget? Spawn(AffixSpawn spawn) => _spawn(spawn);

    public event Action<SimulationContext>? Ended;

    internal void RaiseEnded() => Ended?.Invoke(Context);

    internal void RaiseCombatChanged() => CombatChanged?.Invoke(Context);

    internal void RaiseEnemyEntered(EnemyTarget enemy) => EnemyEntered?.Invoke(Context, enemy);
}
