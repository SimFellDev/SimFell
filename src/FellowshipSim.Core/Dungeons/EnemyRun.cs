using FellowshipSim.Core.Engine;

namespace FellowshipSim.Core.Dungeons;

/// <summary>
/// One enemy casting its creature's slots, as its <see cref="CreatureScript"/> sees it: the enemy, the fight, the party and
/// the fight's time, the enemy's phase and health share, the calls of the creature's graphs (<see cref="ChangePhase"/>,
/// <see cref="QueueAbility"/>, <see cref="PauseTimers"/>, <see cref="ResumeTimers"/>), and each cast's start and end.
/// <see cref="SimulationContext.StartEnemyActions"/> makes it.
/// </summary>
public sealed class EnemyRun
{
    private readonly EnemyActions _actions;

    internal EnemyRun(EnemyActions actions, EnemyTarget enemy)
    {
        _actions = actions;
        Enemy = enemy;
    }

    public EnemyTarget Enemy { get; }

    public SimulationContext Context => _actions.Context;

    /// <summary>The fight's party, the hero's member first.</summary>
    public IReadOnlyList<PartyMember> Party => Context.Party;

    /// <summary>The fight's time.</summary>
    public SimTime Now => Context.CurrentTime;

    /// <summary>The enemy's health share: 1 at full health, 0 at none.</summary>
    public double HealthShare => Enemy.HealthFraction;

    /// <summary>The tag of the enemy's phase: <see cref="EnemyActions.DefaultCombatPhase"/> as it enters combat.</summary>
    public string Phase => _actions.Phase;

    /// <summary>
    /// The graphs' <c>ChangePhase(tag)</c>: the enemy casts the slots of phase <paramref name="tag"/> from now. Each slot starts
    /// its initial cooldown, but a slot with <see cref="CreatureAbilitySlot.PreserveCooldownBetweenPhases"/>, which keeps the
    /// timer of its ability's slot in the phase before. A cast in progress runs to its end.
    /// </summary>
    public void ChangePhase(string tag) => _actions.ChangePhase(tag);

    /// <summary>
    /// The graphs' <c>ManuallyQueueAbility</c>: the enemy casts its phase's slot of ability <paramref name="abilityId"/> as its
    /// next cast, as the cast in progress ends, whatever the slot's activation, timers and padding. False when the phase has
    /// no such slot in use at the enemy's difficulty.
    /// </summary>
    public bool QueueAbility(int abilityId) => _actions.Queue(abilityId);

    /// <summary>
    /// The phase's slot of ability <paramref name="abilityId"/> casts by its timers from now, its initial cooldown first: a slot
    /// not <see cref="CreatureAbilitySlot.EnabledByDefault"/>, or one disabled. False when the phase has no such slot in use.
    /// </summary>
    public bool EnableAbility(int abilityId) => _actions.Enable(abilityId, true);

    /// <summary>The phase's slot of ability <paramref name="abilityId"/> casts by its timers no more.</summary>
    public bool DisableAbility(int abilityId) => _actions.Enable(abilityId, false);

    /// <summary>
    /// The phase's slot of ability <paramref name="abilityId"/> casts no more by its timers until
    /// <see cref="UnblockAbility"/>, its timer running: a granted tag in the ability's <c>ActivationBlockedTags</c>.
    /// </summary>
    public bool BlockAbility(int abilityId) => _actions.Block(abilityId, true);

    /// <summary>The phase's slot of ability <paramref name="abilityId"/> casts by its timers again.</summary>
    public bool UnblockAbility(int abilityId) => _actions.Block(abilityId, false);

    /// <summary>
    /// The enemy's haste (an effect's <c>Haste</c> modifier): its casts and channels take 1 / (1 + haste) of their seconds. 0
    /// as it enters combat. An auto attack's cooldown is divided by 1 + haste as it starts; the other slots' timers do not
    /// change with it.
    /// </summary>
    public double Haste
    {
        get => _actions.Haste;
        set => _actions.Haste = value;
    }

    /// <summary>The graphs' <c>PauseAbilityTimer</c>: no slot's timer runs, and no slot casts by its timer, until <see cref="ResumeTimers"/>.</summary>
    public void PauseTimers() => _actions.Pause();

    /// <summary>Each slot's timer runs on from where <see cref="PauseTimers"/> held it.</summary>
    public void ResumeTimers() => _actions.Resume();

    /// <summary>True between <see cref="PauseTimers"/> and <see cref="ResumeTimers"/>.</summary>
    public bool TimersPaused => _actions.Paused;

    /// <summary>Raised as the enemy begins a cast of a slot.</summary>
    public event Action<EnemyRun, CreatureAbilitySlot>? CastStarted;

    /// <summary>Raised as a cast of a slot ends, its channel included: true for a completed cast, false for one stopped.</summary>
    public event Action<EnemyRun, CreatureAbilitySlot, bool>? CastEnded;

    /// <summary>
    /// Raised as the enemy leaves combat (its death), after <see cref="CastEnded"/> of a cast in progress: the script's last
    /// call, in which <see cref="CastNow"/> still casts.
    /// </summary>
    public event Action<EnemyRun>? LeftCombat;

    /// <summary>
    /// The phase's slot of ability <paramref name="abilityId"/> casts at once, with no cast time, channel or timer: its
    /// members by its rule or the script's <see cref="CreatureScript.Members"/>, <see cref="EnemyTarget.SlotCast"/>,
    /// <see cref="EnemyTarget.SlotCastDone"/> and its hits. A cast in progress runs on. False when the phase has no such
    /// slot in use.
    /// </summary>
    public bool CastNow(int abilityId) => _actions.CastNow(abilityId);

    internal void RaiseLeftCombat() => LeftCombat?.Invoke(this);

    internal void RaiseCastStarted(CreatureAbilitySlot slot) => CastStarted?.Invoke(this, slot);

    internal void RaiseCastEnded(CreatureAbilitySlot slot, bool completed) => CastEnded?.Invoke(this, slot, completed);

    /// <summary><paramref name="action"/> runs <paramref name="seconds"/> from now while the enemy is in combat.</summary>
    public void After(double seconds, Action<EnemyRun> action) =>
        Context.Schedule(SimTime.FromSeconds(seconds), _ => { if (!_actions.IsStopped) action(this); }, "Creature script");

    /// <summary>
    /// <paramref name="action"/> runs once, as the enemy's health share first falls to <paramref name="share"/> or under while
    /// it is in combat: at once when it already has. An enemy whose health follows the fight's time reaches it at a time known
    /// now; the health of another is read each <see cref="HealthPollSeconds"/>.
    /// </summary>
    public void AtHealthShare(double share, Action<EnemyRun> action)
    {
        if (_actions.IsStopped) return;
        if (HealthShare <= share)
        {
            action(this);
            return;
        }
        if (Enemy.HealthFollowsTime)
        {
            // The health falls in a straight line to none at DiesAt.
            double left = (Enemy.DiesAt - Now).TotalSeconds;
            // Time is in whole milliseconds: a wait under one reaches the share at the next.
            After(Math.Max(0.001, left * (HealthShare - share) / HealthShare), run => run.AtHealthShare(share, action));
            return;
        }
        After(HealthPollSeconds, run => run.AtHealthShare(share, action));
    }

    /// <summary>The seconds between two reads of the health of an enemy whose health follows damage (<see cref="AtHealthShare"/>).</summary>
    public const double HealthPollSeconds = 0.25;
}
