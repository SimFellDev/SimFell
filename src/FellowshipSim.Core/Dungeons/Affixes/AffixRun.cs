using FellowshipSim.Core.Engine;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// One dungeon fight as its affixes see it: the hero, the dungeon, whether the party is in combat and in a boss fight, each
/// enemy entering combat, and enemies the affix adds to the run in progress. <see cref="DungeonFight"/> makes it.
/// </summary>
internal sealed class AffixRun
{
    private readonly Func<string, double, double, bool, double, EnemyTarget?> _spawn;
    private readonly Func<bool> _inCombat, _bossFight;

    internal AffixRun(SimulationContext context, Hero hero, DungeonProfile dungeon, Func<bool> inCombat, Func<bool> bossFight,
        Func<string, double, double, bool, double, EnemyTarget?> spawn, bool incomingDamage = false)
    {
        IncomingDamage = incomingDamage;
        Context = context;
        Hero = hero;
        Dungeon = dungeon;
        _inCombat = inCombat;
        _bossFight = bossFight;
        _spawn = spawn;
    }

    public SimulationContext Context { get; }

    /// <summary>
    /// True in a fight with the setting <c>incoming_damage</c>: the enemies act on the party, so an affix's enemy scales and
    /// damage on the party apply. With it false an affix changes the hero and nothing else, and a result is as it was.
    /// </summary>
    public bool IncomingDamage { get; }

    public Hero Hero { get; }

    public DungeonProfile Dungeon { get; }

    /// <summary>
    /// Multiplies <paramref name="enemy"/>'s maximum health by <paramref name="health"/> and adds <paramref name="damage"/> to
    /// its <see cref="EnemyTarget.DamageScales"/>. Nothing with <see cref="IncomingDamage"/> false.
    /// </summary>
    public void Scale(EnemyTarget enemy, double health, double damage)
    {
        if (!IncomingDamage) return;
        enemy.MaxHealth *= health;
        if (damage != 1.0) enemy.DamageScales.Add(damage);
    }

    /// <summary>
    /// The affix's hit on <paramref name="member"/> through <see cref="SimulationContext.DealDamageTo"/>: <paramref name="amount"/>
    /// times the dungeon's <see cref="DungeonProfile.DamageScale"/> (the game's capped difficulty scale, which no difficulty of
    /// the game data reaches) times the preset's spread roll, divided by <paramref name="divisor"/>, magic damage with the
    /// preset's flags. Nothing for a member that takes no damage or is dead, and with <see cref="IncomingDamage"/> false.
    /// </summary>
    public void Hit(PartyMember member, int abilityId, string name, double amount, EffectCalculationPreset preset, double divisor = 1.0,
        bool difficultyScale = true)
    {
        if (!IncomingDamage || !member.TakesDamage || member.Health.IsDead) return;
        double raw = amount * (difficultyScale ? Dungeon.DamageScale : 1.0) / divisor * Context.Outcomes.RollIncomingSpread(preset.DefaultSpread, Context);
        Context.DealDamageTo(member, new IncomingHit(Environment, abilityId, name, raw, DamageSchool.Magic, preset.Flags));
    }

    /// <summary>The members alive now.</summary>
    public IEnumerable<PartyMember> Living => Context.Party.Where(m => !m.Health.IsDead);

    /// <summary>The enemy of an affix's own damage on a member: the environment, with no creature.</summary>
    public EnemyTarget Environment => _environment ??= new EnemyTarget(-1, 1, "Environment");

    private EnemyTarget? _environment;

    /// <summary>True while an enemy is in combat.</summary>
    public bool InCombat => _inCombat();

    /// <summary>True while a boss is in combat.</summary>
    public bool BossFight => _bossFight();

    /// <summary>Raised as the party enters combat or leaves it (<see cref="InCombat"/>).</summary>
    public event Action<SimulationContext>? CombatChanged;

    /// <summary>Raised as a boss fight begins or ends (<see cref="BossFight"/>).</summary>
    public event Action<SimulationContext>? BossChanged;

    internal void RaiseBossChanged() => BossChanged?.Invoke(Context);

    /// <summary>Raised as an enemy enters combat, an enemy of the dungeon's text or one an affix spawned.</summary>
    public event Action<SimulationContext, EnemyTarget>? EnemyEntered;

    /// <summary>
    /// An enemy <paramref name="name"/> enters combat now in the run in progress, with <paramref name="hitPoints"/> before the
    /// difficulty's scale and <paramref name="spirit"/> Spirit Points, and dies <paramref name="seconds"/> later. Null when no
    /// run is in progress.
    /// </summary>
    public EnemyTarget? Spawn(string name, double hitPoints, double seconds, bool priority, double spirit) =>
        _spawn(name, hitPoints, seconds, priority, spirit);

    /// <summary>Raised as the fight ends: an affix undoes what it did to the hero, who fights the next fight.</summary>
    public event Action<SimulationContext>? Ended;

    internal void RaiseEnded() => Ended?.Invoke(Context);

    internal void RaiseCombatChanged() => CombatChanged?.Invoke(Context);

    internal void RaiseEnemyEntered(EnemyTarget enemy) => EnemyEntered?.Invoke(Context, enemy);
}
