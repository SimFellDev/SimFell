using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FellowshipSim.Core.Engine;

public class SimulationContext
{
    private readonly Dictionary<(int Id, int InstanceId), EnemyTarget> _enemyLookup = new();
    private readonly List<EnemyTarget> _enemies = new();

    // Damage by name, in the order the names first dealt damage; names equal but for case share one total. Speed: a hit
    // finds its total by its name's string instance (hits use a few, mostly constants) without hashing the characters.
    private readonly List<(string Name, double Damage)> _damageByName = new();
    private readonly Dictionary<string, int> _damageSlotByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _damageSlotByInstance = new(ReferenceEqualityComparer.Instance);
    // Speed: the slots of recent name instances, one per bits of the instance's hash code, ahead of the dictionary.
    private const int RecentDamageNames = 64;
    private readonly string?[] _recentDamageNames = new string?[RecentDamageNames];
    private readonly int[] _recentDamageSlots = new int[RecentDamageNames];

    public Hero Player { get; }
    public SimTime CurrentTime { get; private set; } = SimTime.Zero;
    public IReadOnlyList<EnemyTarget> AllEnemies => _enemies;

    /// <summary>The enemies in combat now (a snapshot: rebuilt, not changed, when one arrives, dies or leaves).</summary>
    public IReadOnlyList<EnemyTarget> ActiveEnemies
    {
        get
        {
            if (_activeEnemies == null)
            {
                var active = new List<EnemyTarget>();
                foreach (var e in _enemies)
                {
                    if (!e.IsSleeping) active.Add(e);
                }
                _activeEnemies = active;
            }
            return _activeEnemies;
        }
    }
    private List<EnemyTarget>? _activeEnemies;

    /// <summary>The enemies in combat now other than <paramref name="target"/>, in the same order (a snapshot, like <see cref="ActiveEnemies"/>).</summary>
    public IReadOnlyList<EnemyTarget> ActiveEnemiesExcept(EnemyTarget? target)
    {
        // Speed: the list is kept until the enemies in combat or the target change; it is never changed once made.
        var active = ActiveEnemies;
        if (_others == null || !ReferenceEquals(active, _othersOf) || target != _othersExcept)
        {
            var others = new List<EnemyTarget>(active.Count);
            foreach (var e in active)
            {
                if (e != target) others.Add(e);
            }
            (_others, _othersOf, _othersExcept) = (others, active, target);
        }
        return _others;
    }
    private List<EnemyTarget>? _others;
    private IReadOnlyList<EnemyTarget>? _othersOf;
    private EnemyTarget? _othersExcept;

    public SimulationKernel Kernel { get; } = new();

    /// <summary>The fraction of a full tick being dealt right now (below 1 during a partial final tick of a periodic effect).</summary>
    public double CurrentTickFraction { get; internal set; } = 1.0;

    /// <summary>The period timer (<see cref="HastedTimer.StartPeriod"/>) whose tick is executing right now.</summary>
    public HastedTimer? ExecutingTick { get; internal set; }

    /// <summary>The periodic effect whose tick is being asked for (<see cref="IOutcomeSource.TickAt"/>) or dealt right now.</summary>
    public PeriodicEffect? CurrentPeriodicEffect { get; internal set; }

    /// <summary>The hit being released (<see cref="IOutcomeSource.ResolveHit"/>) or landed (<see cref="IOutcomeSource.Land"/>) right now.</summary>
    public PendingHit? CurrentHit { get; private set; }

    /// <summary>How early an ability may come off the global cooldown (a replay allows server-frame and latency slack).</summary>
    public double GlobalCooldownToleranceSeconds { get; set; }

    /// <summary>The time the fight ends; <see cref="SimTime.Infinite"/> when it has no set end.</summary>
    public SimTime FightEnd { get; set; } = SimTime.Infinite;

    /// <summary>True while a dungeon boss is in combat, or in a training dummy fight against a boss.</summary>
    public bool Boss { get; set; }

    /// <summary>True while the final boss of a dungeon is in combat.</summary>
    public bool FinalBoss { get; set; }

    /// <summary>True while a dungeon enemy that is not a boss is in combat.</summary>
    public bool Trash { get; set; }

    /// <summary>The estimated start of the next dungeon pull with enemies that are not bosses; <see cref="SimTime.Infinite"/> when none follows or no estimate is possible.</summary>
    public SimTime NextTrashAt { get; set; } = SimTime.Infinite;

    /// <summary>The estimated start of the next dungeon pull with a boss; <see cref="SimTime.Infinite"/> when none follows or no estimate is possible.</summary>
    public SimTime NextBossAt { get; set; } = SimTime.Infinite;

    /// <summary>Raised as an enemy first enters the fight.</summary>
    public event Action<EnemyTarget>? EnemySpawned;
    /// <summary>The fight's dice of the hero's own rolls: crits, procs, spread and reactions.</summary>
    public SimulationRng Rng { get; } = new();

    /// <summary>
    /// The fight's second dice: every roll of an incoming hit (<see cref="IOutcomeSource.ResolveIncomingHit"/>) and of the
    /// party's side, so the hero's rolls on <see cref="Rng"/> are the same with and without them. Its seed is
    /// <see cref="SimulationRng.SeedHash"/> of the fight's seed (<see cref="SeedRolls"/>).
    /// </summary>
    public SimulationRng PartyRng { get; } = new(SimulationRng.SeedHash(DefaultSeed));

    /// <summary>The seed of a context's dice before <see cref="SeedRolls"/>.</summary>
    private const int DefaultSeed = 42;

    /// <summary>Seeds <see cref="Rng"/> with <paramref name="seed"/> and <see cref="PartyRng"/> with its <see cref="SimulationRng.SeedHash"/>.</summary>
    public void SeedRolls(int seed)
    {
        Rng.Seed(seed);
        PartyRng.Seed(SimulationRng.SeedHash(seed));
    }

    public IOutcomeSource Outcomes { get; set; }

    /// <summary>
    /// The hero's delays to cast once a hold ends (<see cref="HoldEnds"/>); null for none, as in a replay, which casts at
    /// the log's times.
    /// </summary>
    public ReactionDelays? Reactions { get; set; }

    /// <summary>
    /// How long a proc's gain takes to reach the action lists (<see cref="Aura.Seen"/>); zero for none, as in a replay,
    /// which casts at the log's times.
    /// </summary>
    public SimTime ProcReactionTime { get; set; }

    /// <summary>Until this time the hero is still reacting to the last hold's end, and casts nothing on the global cooldown.</summary>
    public SimTime ReactionEndTime { get; private set; }
    private SimTime _lastHoldEnd;

    /// <summary>
    /// The hero is held by <paramref name="hold"/> until <paramref name="end"/>: the first time a hold ending there is seen,
    /// the hero's reaction to it is rolled (<see cref="IOutcomeSource.ReactionDelay"/>). A hold ending no later than one
    /// already seen rolls nothing.
    /// </summary>
    public void HoldEnds(SimTime end, ReactionHold hold)
    {
        if (Reactions == null || end <= _lastHoldEnd) return;
        _lastHoldEnd = end;
        ReactionEndTime = end + Outcomes.ReactionDelay(hold, Reactions, this);
    }

    public double TotalDamage { get; private set; }

    /// <summary>Damage dealt by name (a new dictionary of the totals so far, in the order the names first dealt damage).</summary>
    public IReadOnlyDictionary<string, double> AbilityDamage
    {
        get
        {
            var totals = new Dictionary<string, double>(_damageByName.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var (name, damage) in _damageByName) totals[name] = damage;
            return totals;
        }
    }

    /// <summary>The slot of <paramref name="name"/>'s total, added when the name first deals damage.</summary>
    private int DamageSlot(string name)
    {
        if (!_damageSlotByName.TryGetValue(name, out int slot))
        {
            slot = _damageByName.Count;
            _damageByName.Add((name, 0.0));
            _damageSlotByName[name] = slot;
        }
        _damageSlotByInstance[name] = slot;
        return slot;
    }

    public SimulationContext(Hero player)
    {
        Player = player;
        player.SimContext = this;
        player.Auras.RunOutIn(this);
        Outcomes = new RandomOutcomeSource(Rng);
        HeroMember = new PartyMember(new PartyMemberSpec(player.Name, player.Record.Role, player.Record.Name, player.Stats.TotalStamina, player.Stats.Armor),
            player, player.Record, takesDamage: true);
        _party.Add(HeroMember);
        HeroMember.Health.Fill();
    }

    // ------------------------------------------------------------------ party

    private readonly List<PartyMember> _party = new();

    /// <summary>The fight's party: the hero's member first, then a member for each spec of <see cref="MakeParty"/>.</summary>
    public IReadOnlyList<PartyMember> Party => _party;

    /// <summary>The hero's member of the party, <see cref="Party"/>'s first.</summary>
    public PartyMember HeroMember { get; }

    /// <summary>
    /// The member an action list's <c>member.*</c> reads: each candidate of a <c>target_if</c> over the party in turn, and the
    /// picked member in that action's <c>if</c>. Null outside them, where <c>member.*</c> reads <see cref="HeroMember"/>.
    /// </summary>
    public PartyMember? AplMember { get; set; }

    /// <summary>
    /// True when a member at 0 health dies (the setting <c>deaths</c>); false stops a member's health at 1
    /// (<see cref="Health.Lose"/>).
    /// </summary>
    public bool Deaths { get; set; } = true;

    /// <summary>The fight's external healing rule (<see cref="Engine.ExternalHealing"/>): a tank's sim with incoming damage; null in every other fight.</summary>
    public ExternalHealing? ExternalHealing { get; internal set; }

    /// <summary>
    /// The fight's party: the hero's member, then a <see cref="PartyActor"/> member for each of <paramref name="specs"/>,
    /// every member at full health. A member takes damage in a sim of a hero with role <see cref="Role.Healer"/>
    /// (<see cref="PartyMember.TakesDamage"/>). A spec whose hero has no record throws an <see cref="ArgumentException"/>.
    /// </summary>
    public void MakeParty(IEnumerable<PartyMemberSpec> specs)
    {
        _party.RemoveRange(1, _party.Count - 1);
        bool healer = Player.Record.Role == Role.Healer;
        foreach (var spec in specs)
        {
            var record = Import.GameHeroData.ByName(spec.Hero)
                ?? throw new ArgumentException($"Party member {spec.Name} has hero {spec.Hero}, which has no hero record", nameof(specs));
            _party.Add(new PartyMember(spec, new PartyActor(spec, record), record, healer));
        }
        foreach (var member in _party) member.Health.Fill();
    }

    /// <summary>
    /// The dead <paramref name="member"/> is back, at <paramref name="share"/> of its max health (at least 1), and raises
    /// <see cref="PartyMember.Revived"/>. Returns false for a member alive.
    /// </summary>
    public bool Revive(PartyMember member, double share)
    {
        if (!member.Health.IsDead) return false;
        member.Health.Revive(share);
        member.RaiseHealthChanged(0.0, this);
        member.RaiseRevived(this);
        return true;
    }

    /// <summary>
    /// <paramref name="member"/> dies now whatever its health, with no <see cref="PartyMember.BeforeDeath"/> asked: a
    /// death the log has.
    /// </summary>
    public void Kill(PartyMember member) => member.Health.Kill(this);

    // ------------------------------------------------------------------ time

    public ScheduledEvent Schedule(SimTime delay, Action<SimulationContext> action, string label = "") =>
        Kernel.ScheduleAt(CurrentTime + delay, action, label);

    public ScheduledEvent ScheduleAt(SimTime time, Action<SimulationContext> action, string label = "") =>
        Kernel.ScheduleAt(time < CurrentTime ? CurrentTime : time, action, label);

    /// <summary>
    /// Moves the queued <paramref name="ev"/> to <paramref name="time"/> with <paramref name="action"/>, as cancelling it and
    /// scheduling a new event would. False when it is no longer queued.
    /// </summary>
    internal bool Reschedule(ref ScheduledEvent ev, SimTime time, Action<SimulationContext> action) =>
        Kernel.Reschedule(ref ev, time < CurrentTime ? CurrentTime : time, action);

    /// <summary>
    /// Advances the clock to <paramref name="time"/>, firing every queued event due on the way in time order (the hero's
    /// aura expiries among them). This is the only way simulation time moves forward.
    /// </summary>
    public void RunUntil(SimTime time) => RunUntil(time, null);

    /// <summary>
    /// Advances the clock as <see cref="RunUntil(SimTime)"/> does, and stops right after an event once <paramref name="stop"/>
    /// holds, the clock at that event. Returns true when it stopped there.
    /// </summary>
    public bool RunUntil(SimTime time, Func<bool>? stop)
    {
        while (Kernel.TryDequeueNode(time) is { } ev)
        {
            if (ev.Time > CurrentTime) CurrentTime = ev.Time;
            if (ev.Hit is { } hit) Land(hit);
            else ev.Action!(this);
            if (stop != null && stop()) return true;
        }
        if (time > CurrentTime) CurrentTime = time;
        return false;
    }

    // ------------------------------------------------------------------ enemies

    public EnemyTarget GetOrSpawnEnemy(int id, int instanceId, string name = "Target")
    {
        var key = (id, instanceId);
        if (!_enemyLookup.TryGetValue(key, out var enemy))
        {
            // A log names an enemy but has no game ID for it. Where several creatures have the name, the highest Spirit
            // Points count.
            enemy = new EnemyTarget(id, instanceId, name)
            {
                SpiritPointValue = GameCreatures.Named(name).Select(c => c.SpiritPoints).DefaultIfEmpty().Max(),
            };
            _enemyLookup[key] = enemy;
            _enemies.Add(enemy);
            enemy.SleepChanged = () => _activeEnemies = null;
            _activeEnemies = null;
            EnemySpawned?.Invoke(enemy);
        }
        return enemy;
    }

    public EnemyTarget? FindEnemy(int id, int instanceId) =>
        _enemyLookup.TryGetValue((id, instanceId), out var enemy) ? enemy : null;

    /// <summary>An enemy enters combat.</summary>
    public EnemyTarget AddEnemy(int id, int instanceId, string name, double maxHealth = 0)
    {
        var enemy = GetOrSpawnEnemy(id, instanceId, name);
        if (maxHealth > 0)
        {
            enemy.MaxHealth = maxHealth;
            enemy.CurrentHealth = maxHealth;
        }
        enemy.Arise(this);
        return enemy;
    }

    /// <summary>Raised as an enemy dies or leaves combat, before it is removed (effects on it can still resolve).</summary>
    public event Action<SimulationContext, EnemyTarget>? EnemyDemising;

    /// <summary>
    /// The hero interrupts <paramref name="enemy"/>'s cast: it ends with no effect, and <see cref="Hero.OnInterrupt"/> is
    /// raised. Returns false when the enemy was not casting.
    /// </summary>
    public bool Interrupt(EnemyTarget enemy)
    {
        string? ability = enemy.CastAbility;
        if (ability == null || !enemy.CastInterruptible || !enemy.StopCast()) return false;
        enemy.RaiseInterrupted(this);
        Player.TriggerInterrupt(this, enemy, ability);
        return true;
    }

    // ------------------------------------------------------------------ enemy actions

    /// <summary>The values of the enemies' abilities no game data has (<see cref="EnemyAbilityTuning.Logged"/>).</summary>
    public EnemyAbilityTuning EnemyTuning { get; set; } = EnemyAbilityTuning.Logged;

    /// <summary>
    /// <paramref name="enemy"/> is <paramref name="creature"/> at <paramref name="difficulty"/> and casts its ability slots at
    /// the party from now until it leaves combat (<see cref="EnemyActions"/>), with the creature's script of <see cref="Catalog"/>.
    /// A creature with no slot in use and no script casts nothing.
    /// </summary>
    public void StartEnemyActions(EnemyTarget enemy, CodexCreature creature, Dungeons.DifficultyLevel difficulty) =>
        StartEnemyActions(enemy, creature, difficulty, Dungeons.CreatureScript.For(creature.Id));

    /// <summary>
    /// <see cref="StartEnemyActions(EnemyTarget, CodexCreature, Dungeons.DifficultyLevel)"/> with <paramref name="script"/>
    /// in place of the creature's own; null for none.
    /// </summary>
    public void StartEnemyActions(EnemyTarget enemy, CodexCreature creature, Dungeons.DifficultyLevel difficulty, Dungeons.CreatureScript? script)
    {
        enemy.Actions?.Stop();
        enemy.Creature = creature;
        enemy.Difficulty = difficulty;
        var actions = new EnemyActions(this, enemy, creature, difficulty, script);
        enemy.Actions = actions.HasSlots ? actions : null;
        enemy.Actions?.Start();
    }

    /// <summary>
    /// <paramref name="enemy"/> casts its creature's slots no more, and a cast of theirs in progress ends: a script of its own
    /// (an affix's) casts for it.
    /// </summary>
    public void StopEnemyActions(EnemyTarget enemy)
    {
        if (enemy.Actions is not { } actions) return;
        actions.Stop();
        enemy.Actions = null;
        enemy.StopCast();
    }

    /// <summary>The seconds a taunt holds an enemy on the hero: <c>GA_Shared_Passive_FixateHighestThreatToInstigator</c>, the tanks' Taunt "forcing it to attack you for 6 sec".</summary>
    public const double TauntSeconds = 6;

    /// <summary>The hero taunts <paramref name="enemy"/>: its threat target is the hero for <see cref="TauntSeconds"/>.</summary>
    public void Taunt(EnemyTarget enemy) => enemy.TauntedUntil = CurrentTime + SimTime.FromSeconds(TauntSeconds);

    /// <summary>
    /// The member <paramref name="enemy"/>'s threat rules hit: the living hero while a taunt holds, else the first living
    /// member with role <see cref="Role.Tank"/> (the hero's member first), else a random living member, the same one until it
    /// dies. Null when no member is alive.
    /// </summary>
    public PartyMember? ThreatTargetOf(EnemyTarget enemy)
    {
        if (enemy.TauntedUntil > CurrentTime && !HeroMember.Health.IsDead) return HeroMember;
        foreach (var member in _party)
        {
            if (!member.Health.IsDead && member.Spec.Role == Role.Tank) return member;
        }
        if (enemy.RandomThreat is { Health.IsDead: false } held) return held;
        int living = 0;
        foreach (var member in _party)
        {
            if (!member.Health.IsDead) living++;
        }
        if (living == 0) return enemy.RandomThreat = null;
        int pick = Math.Min(living - 1, (int)(PartyRng.NextDouble() * living));
        foreach (var member in _party)
        {
            if (member.Health.IsDead) continue;
            if (pick-- == 0) return enemy.RandomThreat = member;
        }
        return null;
    }

    /// <summary>
    /// The effects on the enemies of the first living member with <see cref="PartyMember.EnemyEffects"/>; null when no such
    /// member lives.
    /// </summary>
    /// <summary>The time the tank member's interrupt is ready again (<see cref="TankMemberEffect.InterruptCooldownSeconds"/>).</summary>
    internal SimTime TankMemberInterruptReadyAt { get; set; } = SimTime.Zero;

    public TankMemberEffect? LivingTankMemberEffects()
    {
        foreach (var member in _party)
        {
            if (member.EnemyEffects is { } effects && !member.Health.IsDead) return effects;
        }
        return null;
    }

    /// <summary>The end of the hero's stun: until then the hero casts nothing.</summary>
    public SimTime HeroStunnedUntil { get; private set; } = SimTime.Zero;

    /// <summary>An enemy's stun on the hero: its cast and channel end, and it casts nothing for <paramref name="seconds"/>.</summary>
    public void StunHero(double seconds)
    {
        var until = CurrentTime + SimTime.FromSeconds(seconds);
        if (until <= HeroStunnedUntil) return;
        HeroStunnedUntil = until;
        CancelCast(Player);
        StopChannel(Player);
        // The hero decides again as the stun ends.
        ScheduleAt(until, static _ => { }, "Stun ends");
    }

    /// <summary>
    /// An enemy leaves combat: <paramref name="defeated"/> for one the party defeats, <paramref name="died"/> for one that dies.
    /// </summary>
    public void RemoveEnemy(EnemyTarget enemy, bool defeated = false, bool died = false)
    {
        if (enemy.IsSleeping) return;
        EnemyDemising?.Invoke(this, enemy);
        if (defeated) Player.TriggerEnemyDefeated(this, enemy);
        enemy.Demise(this);
        enemy.HasDied = died;
        if (Player.CurrentTarget == enemy)
        {
            Player.CurrentTarget = ActiveEnemies.FirstOrDefault()!;
        }
    }

    // ------------------------------------------------------------------ casting

    /// <summary>
    /// Starts casting <paramref name="ability"/>. Instant abilities resolve immediately; abilities with a
    /// cast time resolve when the cast completes (scheduled, or forced by <see cref="CompleteCast"/>).
    /// </summary>
    /// <param name="force">Cast even if the ability is not ready (cooldown, resources, global cooldown); a replay uses this
    /// to follow the log 1:1. A missing cooldown charge is granted so the cast still starts its cooldown.</param>
    /// <param name="member">The party member of an ability with a party member target (<see cref="Ability.TargetKind"/>); the
    /// hero's member when null. The cast, its channel and each cast hook have it (<see cref="Hero.CastMember"/>).</param>
    public CastAttempt BeginCast(Hero hero, Ability ability, EnemyTarget? target, bool force = false, PartyMember? member = null)
    {
        // The server activates a player's ability from the client's request or its ability queue before the frame's timers
        // (client RPCs and actor ticks, then the timers), unless an ability's end in the frame's timers flushes the
        // queue: a tick's execution, or a cast's completion or a channel's end right before.
        int outer = AbilityActivation;
        if (ExecutingTick == null && (CurrentTime - _lastAbilityEnd).TotalSeconds > AbilityQueueWindowSeconds) AbilityActivation = ++_activations;
        try { return Activate(hero, ability, target, force, CastMemberOf(hero, ability, member)); }
        finally { AbilityActivation = outer; }
    }

    /// <summary>
    /// The member a cast of <paramref name="ability"/> targets: <paramref name="member"/>, or the hero's member when none is
    /// given, for an ability with a party member target; the hero's member for one that targets the hero;
    /// <paramref name="member"/> for an ability with <see cref="Ability.HealsAnAlly"/>; null otherwise.
    /// </summary>
    private PartyMember? CastMemberOf(Hero hero, Ability ability, PartyMember? member) => ability.TargetKind switch
    {
        AbilityTargetKind.LivingMember or AbilityTargetKind.DeadMember => member ?? MemberOf(hero),
        AbilityTargetKind.Hero => MemberOf(hero),
        _ => ability.HealsAnAlly ? member : null,
    };

    /// <summary>The party member whose actor is <paramref name="actor"/>; the hero's member for an actor of no member.</summary>
    public PartyMember MemberOf(Actor actor)
    {
        if (ReferenceEquals(actor, HeroMember.Actor)) return HeroMember;
        foreach (var member in _party)
        {
            if (ReferenceEquals(member.Actor, actor)) return member;
        }
        return HeroMember;
    }

    /// <summary>The ability of the last cast started in this fight (<c>prev.&lt;ability&gt;</c>); null before the first.</summary>
    public Ability? PreviousCast { get; private set; }

    /// <summary>
    /// The ability of the last cast started on the global cooldown in this fight (<c>prev_gcd.&lt;ability&gt;</c>); null before
    /// the first. A cast with <see cref="Ability.IgnoresGcd"/> leaves it as it is.
    /// </summary>
    public Ability? PreviousGcdCast { get; private set; }

    /// <summary>
    /// The ability activation running before the frame's timers (numbered, 0 when none): a haste change in it re-arms a
    /// damage over time's period with the time left measured from the frame before (<see cref="HastedTimer"/>).
    /// </summary>
    public int AbilityActivation { get; private set; }
    private int _activations;

    /// <summary>
    /// How long after a cast's completion or a channel's end a cast still comes from the ability queue that end flushed,
    /// in the same server frame (a replay allows the spread of a frame's events in the log).
    /// </summary>
    public double AbilityQueueWindowSeconds { get; set; }
    private SimTime _lastAbilityEnd = SimTime.FromSeconds(-1.0);

    private CastAttempt Activate(Hero hero, Ability ability, EnemyTarget? target, bool force, PartyMember? member)
    {
        // A dead hero casts nothing; a replay follows the log's casts.
        if (!force && hero == Player && HeroMember.Health.IsDead) return CastAttempt.Rejected("dead");
        if (!force && hero == Player && CurrentTime < HeroStunnedUntil) return CastAttempt.Rejected("stunned");
        if (!ability.CanCast(this, out var reason))
        {
            if (!force) return CastAttempt.Rejected(reason ?? "cannot cast");
            if (ability.Cooldown > SimTime.Zero) hero.CooldownOf(ability).GrantCharge(CurrentTime);
        }

        if (hero.CurrentCast != null && !ability.IgnoresGcd)
        {
            return CastAttempt.Rejected($"already casting {hero.CurrentCast.Ability.Name}");
        }

        // An ability off the global cooldown goes during a cast or a channel when it is instant: one with a cast time or a
        // channel of its own waits for the running one to end.
        var running = hero.CurrentCast?.Ability ?? hero.CurrentChannel?.Ability;
        if (running != null && ability.IgnoresGcd && !force
            && (ability.IsChanneled || ability.GetAdjustedCastTime(CurrentTime) > SimTime.Zero))
        {
            return CastAttempt.Rejected($"already casting {running.Name}");
        }

        if (!ability.IgnoresGcd)
        {
            double left = (hero.GlobalCooldownEndTime - CurrentTime).TotalSeconds;
            if (left > GlobalCooldownToleranceSeconds && !force && !ability.UsableDuringGcd)
            {
                return CastAttempt.Rejected($"on global cooldown ({left:F2}s remaining)");
            }
            if (CurrentTime < ReactionEndTime && !force && !ability.UsableDuringGcd)
            {
                return CastAttempt.Rejected($"reacting ({(ReactionEndTime - CurrentTime).TotalSeconds:F3}s remaining)");
            }
            StopChannel(hero);
            double gcd = ability.GlobalCooldownSeconds ?? hero.GlobalCooldownSeconds;
            if (ability.GlobalCooldownScalesWithHaste ?? hero.GlobalCooldownScalesWithHaste) gcd /= 1.0 + hero.GetHaste(CurrentTime);
            hero.GlobalCooldownEndTime = CurrentTime + SimTime.FromSeconds(gcd);
            PreviousGcdCast = ability;
        }

        var castTime = ability.GetAdjustedCastTime(CurrentTime);
        PreviousCast = ability;
        var outerMember = hero.CastMember;
        hero.CastMember = member;
        try { hero.TriggerCastStarted(ability, target, CurrentTime); }
        finally { hero.CastMember = outerMember; }

        if (castTime == SimTime.Zero)
        {
            FinishCast(hero, ability, target, member);
            return CastAttempt.Resolved(castTime);
        }

        BeginCast(hero, ability, target, castTime, member);
        return CastAttempt.Casting(castTime);
    }

    // A method of its own, so Activate allocates the closure only for a cast with a cast time: a closure's captures are
    // allocated where their scope begins.
    private void BeginCast(Hero hero, Ability ability, EnemyTarget? target, SimTime castTime, PartyMember? member)
    {
        var cast = new ActiveCast(ability, target, CurrentTime, CurrentTime + castTime) { Member = member };
        cast.CompletionEvent = ScheduleAt(cast.EndTime, c => c.CompleteCast(hero), ability.Name);
        hero.CurrentCast = cast;
    }

    /// <summary>
    /// Moves the hero's current cast to complete at <paramref name="time"/> instead of when its cast time runs out
    /// (e.g. the player's latency). Returns false if nothing was being cast.
    /// </summary>
    public bool SetCastCompletion(Hero hero, SimTime time)
    {
        var cast = hero.CurrentCast;
        if (cast == null) return false;
        cast.CompletionEvent?.Cancel();
        cast.CompletionEvent = ScheduleAt(time, c => { if (hero.CurrentCast == cast) c.CompleteCast(hero); }, cast.Ability.Name);
        return true;
    }

    /// <summary>Completes the hero's current cast now. Returns false if nothing was being cast.</summary>
    public bool CompleteCast(Hero hero)
    {
        var cast = hero.CurrentCast;
        if (cast == null) return false;
        cast.CompletionEvent?.Cancel();
        FinishCast(hero, cast.Ability, cast.Target, cast.Member);
        _lastAbilityEnd = CurrentTime;
        return true;
    }

    /// <summary>Cancels the hero's current cast without any of its effects. Returns false if nothing was being cast.</summary>
    public bool CancelCast(Hero hero)
    {
        var cast = hero.CurrentCast;
        if (cast == null) return false;
        cast.CompletionEvent?.Cancel();
        hero.CurrentCast = null;
        // Cancelling a cast frees the global cooldown it started (combat logs, 10 Rime logs: instants cast
        // after a cancelled Frost Bolt, inside its global cooldown).
        if (hero.GlobalCooldownEndTime > CurrentTime) hero.GlobalCooldownEndTime = CurrentTime;
        var outerMember = hero.CastMember;
        hero.CastMember = cast.Member;
        try { hero.TriggerCastCancelled(cast.Ability, cast.Target, CurrentTime); }
        finally { hero.CastMember = outerMember; }
        return true;
    }

    /// <summary>Stops the hero's current channel early. Returns false if nothing was being channeled.</summary>
    public bool StopChannel(Hero hero)
    {
        var channel = hero.CurrentChannel;
        if (channel == null) return false;
        channel.Ticks.Stop(this);
        return true;
    }

    /// <summary>
    /// Stops the hero's current channel by the player's choice (an action list's <c>interrupt_if</c>): the hold of the
    /// channel ends now, so the reaction rolled for its full length (<see cref="HoldEnds"/>) is gone, and the next cast
    /// waits only for the global cooldown. Returns false if nothing was being channeled.
    /// </summary>
    public bool InterruptChannel(Hero hero)
    {
        if (!StopChannel(hero)) return false;
        if (ReactionEndTime > CurrentTime) ReactionEndTime = CurrentTime;
        if (_lastHoldEnd > CurrentTime) _lastHoldEnd = CurrentTime;
        return true;
    }

    private void FinishCast(Hero hero, Ability ability, EnemyTarget? target, PartyMember? member)
    {
        // An instant off-GCD ability used mid-cast leaves that cast running.
        if (hero.CurrentCast?.Ability == ability) hero.CurrentCast = null;
        var outerMember = hero.CastMember;
        hero.CastMember = member;
        try
        {
            // Untargeted casts act on the hero's current target where they need one; cast events keep the cast's own target.
            ability.ResolveCast(this, target ?? hero.CurrentTarget);
            hero.TriggerCastCompleted(ability, target, CurrentTime);
        }
        finally { hero.CastMember = outerMember; }

        if (ability.IsChanneled)
        {
            BeginChannel(hero, ability, target, member);
        }
    }

    private void BeginChannel(Hero hero, Ability ability, EnemyTarget? target, PartyMember? member)
    {
        double period = ability.ChannelTickPeriodFor(this) / (1.0 + hero.GetHaste(CurrentTime));
        ActiveChannel? channel = null;
        var ticks = PeriodicEffect.Begin(
            this,
            ability.Name,
            ability.ChannelDuration.TotalSeconds,
            period,
            ability.ChannelTicksOnStart,
            ability.ChannelPartialFinalTick,
            onTick: (c, fraction) =>
            {
                var outerMember = hero.CastMember;
                hero.CastMember = member;
                try
                {
                    ability.OnChannelTick(c, target ?? hero.CurrentTarget, fraction);
                    hero.TriggerChannelTick(ability, target ?? hero.CurrentTarget, fraction, c);
                }
                finally { hero.CastMember = outerMember; }
            },
            onEnd: (c, clipped) =>
            {
                if (hero.CurrentChannel == channel) hero.CurrentChannel = null;
                var outerMember = hero.CastMember;
                hero.CastMember = member;
                try
                {
                    ability.OnChannelEnd(c, target ?? hero.CurrentTarget, clipped);
                    hero.TriggerChannelEnded(ability, target, c.CurrentTime, clipped);
                }
                finally { hero.CastMember = outerMember; }
                if (!clipped) _lastAbilityEnd = c.CurrentTime;
            },
            // Combat logs: channel ticks come one server frame after the channel starts (Freezing Torrent @ 34.229 ->
            // 34.264, @ 49.522 -> 49.557; Chronoshift @ 24.012 -> 24.045), while the channel still ends on time.
            tickDelaySeconds: PeriodicEffect.ServerFrameSeconds,
            minPartialSeconds: ability.ChannelFinalTickAlways ? 0.0 : PeriodicEffect.ServerFrameSeconds);

        if (ticks.IsActive)
        {
            channel = new ActiveChannel(ability, target, ticks) { Member = member };
            hero.CurrentChannel = channel;
        }
    }

    // ------------------------------------------------------------------ damage

    /// <summary>
    /// A grievous crit's multiplier is (crit chance - 1) x this + the crit multiplier (game data).
    /// </summary>
    public const double GrievousCritScalar = 1.0;

    /// <summary>The numbers of a hit at a moment: base damage (before crit and spread), crit chance and crit multiplier.</summary>
    public readonly record struct HitNumbers(double BaseDamage, double CritChance, double CritMultiplier);

    /// <summary>
    /// Deals one hit. <paramref name="compute"/> gives the hit's numbers from the current state; it is evaluated on
    /// release (to decide crit and travel) and again on landing, where damage is dealt with the stats at that moment.
    /// Crit chance above 100% is a grievous crit: base x (crit multiplier + overflow x <see cref="GrievousCritScalar"/>).
    /// <paramref name="onLanded"/> is called with the damage actually dealt, once the hit lands (0 when it hit nothing).
    /// A <paramref name="snapshot"/> hit keeps the numbers it had on release.
    /// </summary>
    public double ApplyDamage(Hero source, EnemyTarget? target, int abilityId, string abilityName, bool canCrit,
        Func<SimulationContext, HitNumbers> compute, bool? forcedCrit = null, Action<SimulationContext, double>? onLanded = null,
        bool snapshot = false)
    {
        var hit = RentHit(source, target, abilityId, abilityName, canCrit, forcedCrit, onLanded, snapshot);
        hit.FromCompute(compute);
        return ApplyDamage(hit);
    }

    /// <summary>
    /// Deals one hit with fixed numbers (no dependence on the moment it lands). A <paramref name="snapshot"/> hit lands
    /// with the time of its release. A hit with an <paramref name="abilityGroup"/> is part of that ability in the report.
    /// </summary>
    public double ApplyDamage(Hero source, EnemyTarget? target, double baseDamage, int abilityId, string abilityName,
        bool canCrit, double critChance, double critMultiplier, bool? forcedCrit = null, bool snapshot = false,
        string? abilityGroup = null)
    {
        var hit = RentHit(source, target, abilityId, abilityName, canCrit, forcedCrit, onLanded: null, snapshot);
        hit.FromNumbers(new HitNumbers(baseDamage, critChance, critMultiplier));
        hit.Group = abilityGroup;
        return ApplyDamage(hit);
    }

    // Speed: hits are pooled. A hit returns to the pool once it has landed; one still travelling when the fight resets
    // leaves the queue with it.
    private readonly Stack<PendingHit> _hitPool = new();

    /// <summary>A hit from the pool, to be filled with its numbers and dealt with <see cref="ApplyDamage(PendingHit)"/>.</summary>
    internal PendingHit RentHit(Hero source, EnemyTarget? target, int abilityId, string abilityName, bool canCrit, bool? forcedCrit,
        Action<SimulationContext, double>? onLanded, bool snapshot)
    {
        var hit = _hitPool.TryPop(out var pooled) ? pooled : new PendingHit();
        hit.Begin(source, target, abilityId, abilityName, canCrit, forcedCrit, onLanded, snapshot);
        return hit;
    }

    /// <summary>Releases <paramref name="hit"/>: decides its crit and travel, and lands it now or after its travel time.</summary>
    internal double ApplyDamage(PendingHit hit)
    {
        hit.TickFraction = CurrentTickFraction;
        var released = Request(hit);
        hit.Released = released;
        var outer = CurrentHit;
        CurrentHit = hit;
        var outcome = Outcomes.ResolveHit(released, this);
        CurrentHit = outer;
        hit.Outcome = outcome;

        // The hit lands (and triggers procs) after its travel time; damage uses the stats at landing.
        if (outcome.LandingDelay > SimTime.Zero)
        {
            // A damage over time's own hit lands inside the tick that released it.
            hit.Tick = ExecutingTick is { } tick && tick.DamageLogId == hit.AbilityId ? tick : null;
            Kernel.ScheduleAt(CurrentTime + outcome.LandingDelay, hit, hit.AbilityName);
            return released.BaseDamage * (outcome.IsCrit ? released.CritMultiplier : 1.0);
        }
        return Land(hit);
    }

    private HitRequest Request(PendingHit hit)
    {
        var n = hit.Compute(this);
        double chance = 0.0, baseDamage = n.BaseDamage;
        if (hit.CanCrit)
        {
            // Grievous: the crit multiplier plus the overflow (the crit multiplier applies as the hit lands).
            if (n.CritChance > 1.0 && n.CritMultiplier > 0.0)
            {
                baseDamage *= (n.CritMultiplier + (n.CritChance - 1.0) * GrievousCritScalar) / n.CritMultiplier;
            }
            chance = Math.Clamp(n.CritChance, 0.0, 1.0);
        }
        double tickFraction = hit.TickFraction;
        return new HitRequest(hit.Source, hit.Target, hit.AbilityId, hit.AbilityName, baseDamage, hit.CanCrit, chance, n.CritMultiplier, CurrentTime, tickFraction,
            hit.ForcedCrit);
    }

    /// <summary>The hit lands: deals its damage, raises <see cref="Hero.OnDamageDealt"/> and returns it to the pool.</summary>
    private double Land(PendingHit hit)
    {
        if (hit.Tick is { } tick)
        {
            hit.Tick = null;
            if (tick.IsActive && tick.LastTick == hit.Released.Time) return LandInLastTick(tick, hit);
        }
        var outcome = hit.Outcome;
        var onLanded = hit.OnLanded;
        double dealt = 0.0;
        // A hit on a target already gone hits nothing; its projectile still finishes (e.g. a swallow comes back).
        if (outcome.Missed)
        {
            onLanded?.Invoke(this, 0.0);
            ReturnHit(hit);
            return dealt;
        }
        var released = hit.Released;
        var landed = hit.Snapshot || CurrentTime == released.Time ? released : Request(hit);
        var outer = CurrentHit;
        CurrentHit = hit;
        dealt = Outcomes.Land(landed, outcome, this);
        CurrentHit = outer;

        double critChance = landed.ForcedCrit is { } forced ? (forced ? 1.0 : 0.0) : landed.CanCrit ? landed.CritChance : 0.0;
        Deal(hit.Source, hit.Target, hit.AbilityId, hit.AbilityName, dealt, outcome.IsCrit, critChance, hit.Group ?? hit.Ability?.Name);
        Outcomes.HitFinished(this);
        onLanded?.Invoke(this, dealt);
        ReturnHit(hit);
        return dealt;
    }

    // A method of its own, so Land allocates the closure only for a hit in a tick's last execution: a closure's captures
    // are allocated where their scope begins.
    private double LandInLastTick(HastedTimer tick, PendingHit hit)
    {
        double inTick = 0.0;
        tick.RunInLastTick(() => inTick = Land(hit));
        return inTick;
    }

    /// <summary>
    /// Deals a fixed amount with no <see cref="IOutcomeSource"/> call: a replay deals each logged hit no engine hit matched
    /// this way.
    /// </summary>
    public void DealLoggedHit(Hero source, EnemyTarget target, int abilityId, string abilityName, double amount, bool isCrit) =>
        Deal(source, target, abilityId, abilityName, amount, isCrit, isCrit ? 1.0 : 0.0);

    /// <summary>Adds <paramref name="dealt"/> to the totals and the target's health loss, then raises <see cref="Hero.OnDamageDealt"/>.</summary>
    private void Deal(Hero source, EnemyTarget? target, int abilityId, string abilityName, double dealt, bool isCrit, double critChance,
        string? abilityGroup = null)
    {
        TotalDamage += dealt;
        int recent = RuntimeHelpers.GetHashCode(abilityName) & (RecentDamageNames - 1);
        int slot;
        if (ReferenceEquals(_recentDamageNames[recent], abilityName)) slot = _recentDamageSlots[recent];
        else
        {
            if (!_damageSlotByInstance.TryGetValue(abilityName, out slot)) slot = DamageSlot(abilityName);
            _recentDamageNames[recent] = abilityName;
            _recentDamageSlots[recent] = slot;
        }
        CollectionsMarshal.AsSpan(_damageByName)[slot].Damage += dealt;
        if (target != null)
        {
            target.HeroDamage += dealt;
            if (target.MaxHealth > 0) target.CurrentHealth = Math.Max(0.0, target.CurrentHealth - dealt);
        }
        source.TriggerDamageDealt(new DamageContext(source, target, abilityId, abilityName, dealt, isCrit, CurrentTime, this, critChance, abilityGroup));
    }

    private void ReturnHit(PendingHit hit)
    {
        hit.Clear();
        _hitPool.Push(hit);
    }

    /// <summary>Deals one hit using the source's crit chance (plus <paramref name="bonusCritChance"/>) and crit multiplier at landing.</summary>
    public double ApplyDamage(
        Hero source,
        EnemyTarget? target,
        double baseDamage,
        bool canCrit = true,
        double bonusCritChance = 0.0,
        string abilityName = "Direct Hit",
        int abilityId = 0,
        bool? forcedCrit = null) =>
        ApplyDamage(source, target, abilityId, abilityName, canCrit,
            c => new HitNumbers(baseDamage, source.CritChanceAgainst(target, c.CurrentTime) + bonusCritChance, source.CritMultiplier(c.CurrentTime)),
            forcedCrit);

    // ------------------------------------------------------------------ damage taken

    /// <summary>
    /// An enemy's hit on <paramref name="member"/> goes through the member's damage-taken formula, in this order; the terms
    /// of a flag of <see cref="EffectCalculationFlags"/> apply under that flag of the hit's preset alone:
    /// <list type="number">
    /// <item>The outcome (<see cref="IOutcomeSource.ResolveIncomingHit"/>, with the chances of <see cref="IncomingChances"/>):
    /// a miss, a dodge or a parry is a hit of 0. A crit is the raw amount times the enemy's
    /// <see cref="EnemyTarget.CritMultiplier"/>.</item>
    /// <item><see cref="EffectCalculationFlags.Armor"/>: × <see cref="DamageTakenFormula.ArmorMultiplier"/> of the member's
    /// <see cref="StatType.Armor"/>.</item>
    /// <item><see cref="EffectCalculationFlags.Avoidance"/>: × clamp(1 − <see cref="StatType.Avoidance"/>, 0, 1).</item>
    /// <item><see cref="EffectCalculationFlags.IncomingMultipliers"/>: × <see cref="StatType.IncomingDamageMultiplier"/> × the
    /// member's <see cref="PartyMember.IncomingDamageFactors"/>. A hit of an enemy that is no training dummy × the member's
    /// <see cref="PartyMember.OwnDamageTaken"/>, and for a member with no <see cref="PartyMember.TankShares"/> × a living tank
    /// member's <see cref="TankMemberEffect.AllyDamageTaken"/> under the school's incoming multiplier flag, and × its
    /// <see cref="TankMemberEffect.AllyMagicDamageTaken"/> for a magic hit.</item>
    /// <item>The school's pair, each term under its own flag: × clamp(1 − <see cref="StatType.PhysicalDamageReduction"/>, 0, 1)
    /// (<see cref="EffectCalculationFlags.PhysicalDamageReduction"/>) × <see cref="StatType.PhysicalIncomingDamageMultiplier"/>
    /// (<see cref="EffectCalculationFlags.PhysicalIncomingDamageMultiplier"/>) for <see cref="DamageSchool.Physical"/>, × clamp(1 −
    /// <see cref="StatType.MagicDamageReduction"/>, 0, 1) (<see cref="EffectCalculationFlags.MagicDamageReduction"/>) ×
    /// <see cref="StatType.MagicalIncomingDamageMultiplier"/> (<see cref="EffectCalculationFlags.MagicalIncomingDamageMultiplier"/>)
    /// for <see cref="DamageSchool.Magic"/>. The gather of the target's attributes captures an attribute only under its flag
    /// (binary 0x1450DB100, formula 0x145107A70, build 26320967): a magic hit of a preset with the magic flags clear
    /// (High Tide's <c>EnemyPhysicalArea</c>) takes no pair.</item>
    /// <item><see cref="EffectCalculationFlags.AoeMultiplier"/>: × <see cref="StatType.AoeIncomingDamageMultiplier"/>.</item>
    /// <item>A blocked hit: <see cref="DamageTakenFormula.Blocked"/>.</item>
    /// <item>The absorbs outside the member's list take their part (<see cref="PartyMember.ExternalAbsorbs"/>), then the
    /// member's absorbs take theirs of the rest (<see cref="PartyMember.Absorbs"/>).</item>
    /// <item><see cref="StatType.DamageMitigationScale"/>: max(amount × the scale − the absorbed amount, 0), the amount
    /// before the absorbs.</item>
    /// <item><see cref="Health.Lose"/> of the result.</item>
    /// </list>
    /// A member with <see cref="PartyMember.TankShares"/> takes the hit with the flags of <see cref="DamageTakenFormula.TankShareFlags"/>
    /// alone that the hit has, its amount after the outcome times the share of the hit's class (<see cref="DamageTakenShares.ClassOf"/>),
    /// and the share's part counts as mitigated; the hero's auras and absorbs on the member still act on the rest.
    /// Each attribute is the member's base (<see cref="MemberStat"/>) with the modifiers of its actor's auras. The member
    /// raises <see cref="PartyMember.DamageTaken"/> with the result. A dead member takes no hit: the result is 0 and nothing
    /// rolls.
    /// </summary>
    public DamageTaken DealDamageTo(PartyMember member, in IncomingHit hit)
    {
        if (member.Health.IsDead) return default;
        if (member.Actor is Hero target) target.RaiseIncomingHit(hit, this);
        var flags = hit.Flags;
        // A tank member's share of the hit's class stands for its own mitigation and self-healing: the hit keeps the flags of
        // the incoming multipliers and the school pair alone, for the hero's auras on the member.
        double share = 1.0;
        if (member.TankShares is { } shares)
        {
            share = shares.Of(DamageTakenShares.ClassOf(hit.School, flags));
            flags &= DamageTakenFormula.TankShareFlags;
        }
        var outcome = Outcomes.ResolveIncomingHit(hit with { Flags = flags }, member, IncomingChances(member, hit.Enemy, flags), this);
        if (outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry)
        {
            var avoided = new DamageTaken(0, 0, 0, 0, 0, outcome);
            member.RaiseDamageTaken(avoided, hit, this);
            return avoided;
        }
        double amount = hit.Amount;
        if (outcome == IncomingHitOutcome.Crit) amount *= hit.Enemy.CritMultiplier;
        double unmitigated = amount;
        amount *= share;
        double armor = MemberStat(member, StatType.Armor);
        if ((flags & EffectCalculationFlags.Armor) != 0) amount *= DamageTakenFormula.ArmorMultiplier(armor);
        if ((flags & EffectCalculationFlags.Avoidance) != 0) amount *= DamageTakenFormula.Reduction(MemberStat(member, StatType.Avoidance));
        if ((flags & EffectCalculationFlags.IncomingMultipliers) != 0)
            amount *= MemberStat(member, StatType.IncomingDamageMultiplier) * member.IncomingDamageFactor(this);
        // A DPS member's own mitigation and healing, and a living tank member's auras on the other members, on an enemy's hit:
        // a training dummy's damage pattern was measured with both in it, and a replay has the log's auras of the tank on the
        // hero instead (PartyBuffs).
        if (!hit.Enemy.IsTrainingDummy) amount *= member.OwnDamageTaken;
        if (member.TankShares == null && !hit.Enemy.IsTrainingDummy && !Player.FollowsLog && LivingTankMemberEffects() is { } tank)
        {
            // Martial Command's party buff and Grand Melee's friendly aura are the school's incoming damage multipliers.
            if (hit.School == DamageSchool.Magic && (flags & EffectCalculationFlags.MagicalIncomingDamageMultiplier) != 0)
                amount *= tank.AllyDamageTaken * tank.AllyMagicDamageTaken;
            else if (hit.School == DamageSchool.Physical && (flags & EffectCalculationFlags.PhysicalIncomingDamageMultiplier) != 0)
                amount *= tank.AllyDamageTaken;
        }
        amount *= SchoolPair(member, hit.School, flags);
        if ((flags & EffectCalculationFlags.AoeMultiplier) != 0) amount *= MemberStat(member, StatType.AoeIncomingDamageMultiplier);
        double blocked = 0.0;
        if (outcome == IncomingHitOutcome.Block)
        {
            double before = amount;
            amount = DamageTakenFormula.Blocked(amount, MemberStat(member, StatType.BlockDamageReductionMultiplier), armor);
            blocked = Math.Max(0.0, before - amount);
        }
        // The scale multiplies the amount before the absorbs, and the absorbs come off the scaled amount (driver 0x1450DCF40:
        // 0x1451078C0 at 0x1450DD3DE scales Σabsorbed + rest, then max(total − Σabsorbed, 0) at 0x1450DD3E9).
        double external = member.TakeByExternalAbsorbs(amount, this);
        double absorbed = external + member.TakeByAbsorbs(amount - external, this);
        amount = Math.Max(amount * MemberStat(member, StatType.DamageMitigationScale) - absorbed, 0.0);
        double reduced = member.ReduceHit(amount, this);
        amount -= reduced;
        absorbed += reduced;
        var taken = new DamageTaken(unmitigated, unmitigated - amount - absorbed, blocked, absorbed, amount, outcome);
        member.Health.Lose(amount, this);
        member.RaiseDamageTaken(taken, hit, this);
        return taken;
    }

    // The school's pair of terms, each under its own flag of the hit's preset.
    private double SchoolPair(PartyMember member, DamageSchool school, EffectCalculationFlags flags)
    {
        bool physical = school == DamageSchool.Physical;
        double pair = 1.0;
        if ((flags & (physical ? EffectCalculationFlags.PhysicalDamageReduction : EffectCalculationFlags.MagicDamageReduction)) != 0)
            pair *= DamageTakenFormula.Reduction(MemberStat(member, physical ? StatType.PhysicalDamageReduction : StatType.MagicDamageReduction));
        if ((flags & (physical ? EffectCalculationFlags.PhysicalIncomingDamageMultiplier : EffectCalculationFlags.MagicalIncomingDamageMultiplier)) != 0)
            pair *= MemberStat(member, physical ? StatType.PhysicalIncomingDamageMultiplier : StatType.MagicalIncomingDamageMultiplier);
        return pair;
    }

    // ------------------------------------------------------------------ healing and absorbs

    /// <summary>
    /// <paramref name="source"/>'s heal of <paramref name="member"/>: <paramref name="amount"/> (the caster's terms: coefficient,
    /// attribute, Expertise, HealScale and BalancingHealAura) times the crit multiplier on a crit, times the spread, times the
    /// member's <see cref="StatType.IncomingHealMultiplier"/>. The crit and the spread come from
    /// <see cref="IOutcomeSource.ResolveHeal"/>. A crit chance above 1 is a grievous crit: × (crit multiplier + (crit
    /// chance − 1) × <see cref="GrievousCritScalar"/>). Binary: the heal formula 0x145107770 multiplies the spread
    /// (0x1451077A0), IncomingHealSign and IncomingHealMultiplier (0x145107803, 0x145107811), HealScale, the crit (0x145107822,
    /// grievous 0x14510782D), (1 + Expertise) (0x145107844), the partial tick factor (0x145107878) and BalancingHealAura
    /// (0x145107883), with no rounding, and reads no damage reduction of the member. The member's health regains the heal
    /// up to its max (<see cref="Health.Restore"/>), and the rest is the overhealing (0x1450DED34). The caster raises <see cref="Hero.OnHealingDone"/> and the member <see cref="PartyMember.HealingTaken"/>.
    /// A heal on a dead member restores nothing, rolls nothing and raises nothing.
    /// </summary>
    /// <param name="ability">The heal's ability; null for a heal of no ability.</param>
    /// <param name="spread">The heal's spread (<see cref="IncomingRolls.Spread"/>); 0 for none.</param>
    /// <param name="periodic">True for a periodic heal's tick.</param>
    /// <param name="logId">The heal's ID in the logs (<see cref="HealRequest.AbilityId"/>); the ability's ID when null.</param>
    public HealingDone ApplyHeal(Hero source, Ability? ability, PartyMember member, double amount, bool canCrit, double critChance,
        double critMultiplier, double spread, bool periodic = false, int? logId = null)
    {
        if (member.Health.IsDead) return default;
        var outcome = Outcomes.ResolveHeal(new HealRequest(source, member, logId ?? ability?.Id ?? 0, canCrit, critChance, spread), this);
        double multiplier = 1.0;
        if (outcome.IsCrit) multiplier = critChance > 1.0 ? critMultiplier + (critChance - 1.0) * GrievousCritScalar : critMultiplier;
        double heal = amount * multiplier * outcome.Spread * MemberStat(member, StatType.IncomingHealMultiplier);
        double restored = member.Health.Restore(heal, this);
        var done = new HealingDone(restored, Math.Max(0.0, heal - restored), outcome.IsCrit, periodic);
        source.RaiseHealingDone(done, ability, member, this);
        member.RaiseHealingTaken(done, source, ability, this);
        return done;
    }

    /// <summary>
    /// <paramref name="caster"/>'s absorb of effect <paramref name="effectId"/> on <paramref name="member"/>:
    /// <paramref name="amount"/>, the caster's terms (coefficient × attribute × (1 + Expertise) × OutgoingAbsorptionMultiplier,
    /// native 0x14521C000 and 0x14521C037 of <c>CrAddOnAbsorbValue</c> 0x14521BE40), times the member's
    /// <see cref="StatType.IncomingAbsorptionMultiplier"/> (0x14521BFF6), for
    /// <paramref name="durationSeconds"/>, its hits' shares taken at <paramref name="consumptionScaler"/>
    /// (<see cref="Absorb.ConsumptionScaler"/>). It replaces the member's absorb of that effect from that caster
    /// (<see cref="PartyMember.AddAbsorb"/>), and the caster raises <see cref="Hero.OnAbsorbApplied"/>. It ends at its duration
    /// with its unused amount, or when a hit uses it up. A dead member takes none: the result is null.
    /// </summary>
    /// <param name="ability">The absorb's ability (<see cref="Absorb.Ability"/>); null for an absorb of no ability.</param>
    public Absorb? ApplyAbsorb(PartyMember member, Hero caster, int effectId, double amount, double durationSeconds, double consumptionScaler,
        Ability? ability = null)
    {
        if (member.Health.IsDead) return null;
        var absorb = new Absorb(caster, effectId,
            amount * caster.OutgoingAbsorptionMultiplier(CurrentTime) * MemberStat(member, StatType.IncomingAbsorptionMultiplier), consumptionScaler,
            CurrentTime + SimTime.FromSeconds(durationSeconds), ability);
        member.AddAbsorb(absorb);
        caster.RaiseAbsorbApplied(absorb, member, this);
        return absorb;
    }

    /// <summary>
    /// The chances of <paramref name="enemy"/>'s hit with <paramref name="flags"/> on <paramref name="member"/>, each under its
    /// flag (native 0x1450DB760, then 0x1450E3100): <see cref="DamageTakenFormula.MissChance"/>; the member's
    /// <see cref="StatType.DodgeChance"/>, <see cref="StatType.ParryChance"/> and <see cref="StatType.BlockChance"/>, each 0
    /// while the member casts or channels (binary 0x1450E324F); the enemy's <see cref="EnemyTarget.CritChance"/>, at most 1
    /// (0x1450DB7C1).
    /// </summary>
    public IncomingHitChances IncomingChances(PartyMember member, EnemyTarget enemy, EffectCalculationFlags flags)
    {
        bool casting = member.Actor is Hero { CurrentCast: not null } or Hero { CurrentChannel: not null };
        return new(
            (flags & EffectCalculationFlags.Miss) != 0 ? DamageTakenFormula.MissChance : 0.0,
            (flags & EffectCalculationFlags.Dodge) != 0 && !casting ? MemberStat(member, StatType.DodgeChance) : 0.0,
            (flags & EffectCalculationFlags.Parry) != 0 && !casting ? MemberStat(member, StatType.ParryChance) : 0.0,
            (flags & EffectCalculationFlags.Block) != 0 && !casting ? MemberStat(member, StatType.BlockChance) : 0.0,
            (flags & EffectCalculationFlags.Crit) != 0 ? Math.Min(enemy.CritChance, 1.0) : 0.0);
    }

    /// <summary>
    /// An attribute of <paramref name="member"/> now: its base with the modifiers of the member's actor's auras. The bases are
    /// the actor's <see cref="StatBlock.Armor"/>; the dodge, parry and block chances and the
    /// <see cref="StatType.IncomingDamageMultiplier"/> of the member's <see cref="PartyMember.Record"/>;
    /// <see cref="DamageTakenFormula.BlockDamageReductionMultiplier"/>; the actor's <see cref="StatBlock.MaxHealth"/>; 0 for
    /// the reductions and Avoidance; 1 for the other multipliers.
    /// </summary>
    public double MemberStat(PartyMember member, StatType type)
    {
        var record = member.Record;
        double baseValue = type switch
        {
            StatType.Armor => member.Actor.Stats.Armor,
            StatType.DodgeChance => record.DodgeChance,
            StatType.ParryChance => record.ParryChance,
            StatType.BlockChance => record.BlockChance,
            StatType.IncomingDamageMultiplier => record.IncomingDamageMultiplier,
            StatType.BlockDamageReductionMultiplier => DamageTakenFormula.BlockDamageReductionMultiplier,
            StatType.MaxHealth => member.Actor.Stats.MaxHealth,
            StatType.DamageMitigationScale => DamageTakenFormula.DamageMitigationScale,
            StatType.Avoidance or StatType.PhysicalDamageReduction or StatType.MagicDamageReduction => 0.0,
            _ => 1.0,
        };
        return member.Actor.Auras.Fold(type, baseValue, CurrentTime);
    }

    public void Reset()
    {
        CurrentTime = SimTime.Zero;
        _lastAbilityEnd = SimTime.FromSeconds(-1.0);
        PreviousCast = null;
        PreviousGcdCast = null;
        Kernel.Clear();
        // The cleared queue lost the event of the hero's next aura expiry.
        Player.Auras.RunOutIn(this);
        TotalDamage = 0;
        _damageByName.Clear();
        _damageSlotByName.Clear();
        _damageSlotByInstance.Clear();
        Array.Clear(_recentDamageNames);
        foreach (var enemy in _enemies)
        {
            enemy.Auras.ClearAll();
            enemy.IsSleeping = false;
            enemy.HasDied = false;
        }
        foreach (var member in _party) member.Health.Fill();
    }
}

public sealed class ActiveCast
{
    public ActiveCast(Ability ability, EnemyTarget? target, SimTime startTime, SimTime endTime)
    {
        Ability = ability;
        Target = target;
        StartTime = startTime;
        EndTime = endTime;
    }

    public Ability Ability { get; }
    public EnemyTarget? Target { get; }

    /// <summary>The party member the cast targets; null for a cast of an ability with no party member target.</summary>
    public PartyMember? Member { get; init; }

    public SimTime StartTime { get; }
    public SimTime EndTime { get; }
    internal ScheduledEvent? CompletionEvent { get; set; }
}

public sealed class ActiveChannel
{
    public ActiveChannel(Ability ability, EnemyTarget? target, PeriodicEffect ticks)
    {
        Ability = ability;
        Target = target;
        Ticks = ticks;
    }

    public Ability Ability { get; }
    public EnemyTarget? Target { get; }

    /// <summary>The party member the channel targets; null for a channel of an ability with no party member target.</summary>
    public PartyMember? Member { get; init; }

    public PeriodicEffect Ticks { get; }
}

public enum CastStatus
{
    /// <summary>The ability resolved immediately (instant cast).</summary>
    Resolved,
    /// <summary>A cast with a cast time is in progress.</summary>
    Casting,
    /// <summary>The engine refused the cast (cooldown, resources, already casting...).</summary>
    Rejected
}

public readonly record struct CastAttempt(CastStatus Status, SimTime CastTime, string? Reason)
{
    public static CastAttempt Resolved(SimTime castTime) => new(CastStatus.Resolved, castTime, null);
    public static CastAttempt Casting(SimTime castTime) => new(CastStatus.Casting, castTime, null);
    public static CastAttempt Rejected(string reason) => new(CastStatus.Rejected, SimTime.Zero, reason);

    public bool Succeeded => Status != CastStatus.Rejected;
}
