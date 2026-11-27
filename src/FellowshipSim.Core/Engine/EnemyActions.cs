using System.Collections.Concurrent;
using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// One enemy's casts of its creature's ability slots at the party (<see cref="SimulationContext.StartEnemyActions"/>):
/// <list type="bullet">
/// <item>The slots in use are those of the enemy's phase, <see cref="DefaultCombatPhase"/> as it enters combat, with
/// activation <see cref="CreatureActivation.TimerBased"/>, <see cref="CreatureAbilitySlot.EnabledByDefault"/> and a
/// <see cref="CreatureAbilitySlot.DifficultyUnlocked"/> at or under the enemy's difficulty. Each starts its
/// <see cref="CreatureAbilitySlot.InitialCooldown"/> as the enemy enters the phase; a disabled one is ready at once (the
/// auto attacks' first casts are at +0.0 s of an enemy's first logged event in the Cithrel's Fall, Wraithtide Vault and Urrak
/// Markets whole-fight files). The creature's <see cref="CreatureScript"/> changes the phase, queues, enables and disables
/// slots, holds their timers and names the members of an ability with no target rule (<see cref="EnemyRun"/>).</item>
/// <item>With no cast in progress, the enemy casts its ready slot of the highest <see cref="CreatureAbilitySlot.Priority"/>,
/// and of those the one ready first (binary: the candidates' sort predicate 0x145147D90 orders by priority, then by the
/// last commit time plus the drawn timer; nothing is chosen while a slot is active, 0x14514D71A). The game has no order for
/// slots tied on both; the first of the creature's slots casts. The target rule picks the members as the cast starts (the
/// begincast target is the cast target in 24 of 24 Crush Armor casts).</item>
/// <item>A slot's <see cref="CreatureAbilitySlot.Cooldown"/> starts at the cast's end, before its channel (Slicing Blades,
/// ability 737: cast end to next begincast 25.00 s or more in the 10 Cithrel's Fall fights, 153 of 364 within 25.00 to
/// 25.25 s; Crush Armor 18.00 s), or at its start for an ability whose graph commits it as it activates
/// (<see cref="CreatureScript.CommitsAtCastStart"/>). A script's <see cref="CreatureScript.EndDelaySeconds"/>, or else the ability's
/// <see cref="EnemyAbilityTuning.EndDelaySeconds"/>, holds the enemy after the ability's hits until its end. An auto attack's cooldown is divided by the enemy's
/// <see cref="AutoAttackRate"/> as it starts. A slot with a disabled cooldown casts once (binary: OnAbilityEnded sets the slot Disabled
/// at 0x14514E8C9).</item>
/// <item>From the ability's end (its channel's end), after a cast that completed, the enemy's slots but its auto attacks
/// wait out the slot's <see cref="CreatureAbilitySlot.Padding"/> (binary: OnAbilityEnded 0x14514E620 applies the padding
/// effect only for a committed ability, 0x14514E8FA; it blocks every slot but a passive or an auto attack, 0x14514D450).
/// The Barbarous Lasher's auto attack fires 0.80 s after Crush Armor's cast, inside its 1.5 s padding. An auto attack waits
/// for a cast and its channel to end.</item>
/// <item>A timer of <see cref="SlotTimerKind.Range"/> is a uniform roll on <see cref="SimulationContext.PartyRng"/>, drawn each
/// time it starts (binary 0x1451515B1). A slot whose cooldown is a <see cref="SlotTimerKind.Calculation"/> is not in use.</item>
/// <item>A player's interrupt stops a cast with its ability's own flag (<see cref="EnemyTarget.CastInterruptible"/>), and the
/// slot is ready again its <see cref="CreatureAbilitySlot.InterruptCooldown"/> after the interrupt, or
/// <see cref="NoInterruptCooldownSeconds"/> with none (binary: the slot's range is its interrupt cooldown, assigned, from the
/// interrupt, 0x14514C676). <see cref="InterruptPaddingSeconds"/> runs beside it on the enemy's other slots (0x14514EC34). A
/// channel stopped after its cast keeps the cooldown it started when that ends later (0x14514C7C8).</item>
/// <item>A cast the roll of <see cref="EnemyAbilityTuning.StopShare"/> stops ends as an interrupted cast, at
/// <see cref="EnemyAbilityTuning.StopSeconds"/> into it. A cast the roll of
/// <see cref="EnemyAbilityTuning.CrowdControlStopShare"/> stops (the party's crowd control) ends so at
/// <see cref="EnemyAbilityTuning.CrowdControlStopSeconds"/> from the cast's start, and its slot casts again after its
/// <see cref="CreatureAbilitySlot.CcCooldown"/>. A stop past the cast's time stops the ability's channel, its ticks with it
/// (Slicing Blades, ability 737: no tick after the first stun in 93 of 93 stunned channels of the Cithrel's Fall fights).</item>
/// <item>Each hit goes to each member picked with <see cref="PartyMember.TakesDamage"/> true, at the cast's end, or at each
/// <see cref="CreatureAbilitySlot.ChannelTick"/> of its channel. A hit and an applied effect land at their effect's
/// <see cref="EnemyAbilityTuning.EffectShare"/>.</item>
/// </list>
/// </summary>
public sealed class EnemyActions
{
    /// <summary>The phase an enemy enters at its first threat: <c>AIBC_Base</c> OnFirstThreatCallback, <c>ChangePhase(AIPhase.DefaultCombat, 2)</c> at ubergraph offset 428.</summary>
    public const string DefaultCombatPhase = "AIPhase.DefaultCombat";

    /// <summary>
    /// Seconds from a player's interrupt to the slot's next cast when the slot has no interrupt cooldown. Logs (the 56
    /// whole-fight files): Wild Bolt (ability 308) recasts 4.03 s or more after an interrupt (220 recasts, median 4.04 s),
    /// Wild Stampede (2338) 4.04 s (22). The binary readies such a slot at once, behind the interrupt padding and the
    /// ability's own <c>InterruptCooldownDuration</c> (0x1450DA0B0), which the export does not have.
    /// </summary>
    public const double NoInterruptCooldownSeconds = 4;

    /// <summary>
    /// <c>Global.AbilityPadding.Interrupt</c> (<see cref="AiGlobals.InterruptAbilityPadding"/>): the enemy's other slots wait it
    /// out after an interrupt, beside the slot's own interrupt cooldown. Logs (the 56 whole-fight files): the recast after an
    /// interrupt is the slot's interrupt cooldown alone, Shattering Barrier (734) 16.00 s or more against 16 (646 recasts,
    /// median 16.10 s), Frenzy (2042) 22.01 s against 22 (194).
    /// </summary>
    public const double InterruptPaddingSeconds = AiGlobals.InterruptAbilityPadding;

    internal SimulationContext Context { get; }

    private readonly EnemyTarget _enemy;
    private readonly DifficultyLevel _difficulty;
    private readonly CodexCreature _creature;
    // Each phase's slots in use at the difficulty, by priority, then in the creature's order.
    private readonly Dictionary<string, SlotRun[]> _phases;
    // The slots of the enemy's phase.
    private SlotRun[] _slots;
    private string _phase = DefaultCombatPhase;
    private readonly CreatureScript? _script;
    private readonly EnemyRun _run;
    // The slots a script queued, cast first as the cast in progress ends.
    private readonly List<SlotRun> _queued = [];
    private SimTime? _pausedAt;
    private readonly List<PartyMember> _targets = [];
    private readonly List<PartyMember> _pool = [];
    private readonly List<PartyMember> _picked = [];
    private readonly List<PartyMember> _held = [];
    // True while the enemy leaves combat (Stop): the script's last calls.
    private bool _leaving;
    private readonly Action<SimulationContext> _decide, _castDone, _channelDone, _endDelayDone, _tick, _partyStop, _crowdControlStop;
    private readonly Action<SimulationContext, EnemyTarget> _interrupted;
    private Dictionary<(PartyMember, int), PeriodicHit>? _periodic;
    private SimTime _paddingUntil;
    private SlotRun? _casting;
    private ScheduledEvent? _wake, _stop, _ccStop, _nextTick, _end;
    private SimTime _nextTickAt;
    private int _ticksLeft;
    private bool _stopped, _channeling, _committed;

    internal EnemyActions(SimulationContext ctx, EnemyTarget enemy, CodexCreature creature, DifficultyLevel difficulty, CreatureScript? script)
    {
        Context = ctx;
        _enemy = enemy;
        _creature = creature;
        _difficulty = difficulty;
        _script = script;
        _run = new EnemyRun(this, enemy);
        _phases = creature.Abilities.Select((s, i) => (Slot: s, Order: i)).Where(x => Usable(x.Slot, difficulty.Difficulty))
            .GroupBy(x => x.Slot.PhaseTag!)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Slot.Priority).ThenBy(x => x.Order).Select(x => new SlotRun(x.Slot)).ToArray());
        _slots = _phases.GetValueOrDefault(DefaultCombatPhase) ?? [];
        _decide = Decide;
        _castDone = CastDone;
        _channelDone = ChannelDone;
        _endDelayDone = EndDelayDone;
        _tick = Tick;
        _partyStop = PartyStop;
        _crowdControlStop = CrowdControlStop;
        _interrupted = (c, _) => Stopped(c);
    }

    /// <summary>True for a slot an enemy at <paramref name="difficulty"/> casts by its timers.</summary>
    public static bool InUse(CreatureAbilitySlot slot, int difficulty) =>
        slot.PhaseTag == DefaultCombatPhase && slot.Activation == CreatureActivation.TimerBased && slot.EnabledByDefault
        && slot.DifficultyUnlocked <= difficulty && slot.Cooldown.Kind != SlotTimerKind.Calculation;

    /// <summary>
    /// True for a slot a script can cast at <paramref name="difficulty"/> (<see cref="EnemyRun"/>): a slot of a phase with a
    /// tag, unlocked at the difficulty, whose cooldown is no <see cref="SlotTimerKind.Calculation"/>. Of these, a slot
    /// with activation <see cref="CreatureActivation.TimerBased"/> and <see cref="CreatureAbilitySlot.EnabledByDefault"/>
    /// casts by its timers.
    /// </summary>
    private static bool Usable(CreatureAbilitySlot slot, int difficulty) =>
        slot.PhaseTag != null && slot.DifficultyUnlocked <= difficulty && slot.Cooldown.Kind != SlotTimerKind.Calculation;

    /// <summary>True when the enemy has a slot to cast by its timers or a script.</summary>
    internal bool HasSlots => _script != null || _slots.Any(s => s.Timed);

    /// <summary>The tag of the enemy's phase.</summary>
    internal string Phase => _phase;

    /// <summary>True once the enemy has left combat.</summary>
    internal bool IsStopped => _stopped;

    /// <summary>
    /// The enemy's haste: its casts and channels take 1 / (1 + haste) of their seconds (<see cref="EnemyRun.Haste"/>); 0 as it
    /// enters combat.
    /// </summary>
    internal double Haste { get; set; }

    /// <summary>The phase's slot of <paramref name="abilityId"/> casts no more by its timers while blocked, its timer running (<see cref="EnemyRun.BlockAbility"/>).</summary>
    internal bool Block(int abilityId, bool blocked)
    {
        if (_stopped || Array.Find(_slots, s => s.Slot.AbilityId == abilityId) is not { } slot) return false;
        slot.Blocked = blocked;
        Decide(Context);
        return true;
    }

    /// <summary>True while a script holds the slots' timers.</summary>
    internal bool Paused => _pausedAt != null;

    /// <summary>The enemy enters combat: each slot starts its initial cooldown, and the script begins.</summary>
    internal void Start()
    {
        _enemy.Interrupted += _interrupted;
        var now = Context.CurrentTime;
        foreach (var slot in _slots)
        {
            if (slot.Timed) slot.Start(now, Seconds(slot.Slot.InitialCooldown));
        }
        _script?.Begin(_run);
        Decide(Context);
    }

    /// <summary>
    /// The enemy casts the slots of phase <paramref name="tag"/> from now (<see cref="EnemyRun.ChangePhase"/>): each starts its
    /// initial cooldown, but a slot with <see cref="CreatureAbilitySlot.PreserveCooldownBetweenPhases"/> keeps the timer of its
    /// ability's slot in the phase before. A cast in progress runs to its end.
    /// </summary>
    internal void ChangePhase(string tag)
    {
        if (_stopped || tag == _phase) return;
        var before = _slots;
        _phase = tag;
        _slots = _phases.GetValueOrDefault(tag) ?? [];
        var now = Context.CurrentTime;
        foreach (var slot in _slots)
        {
            slot.Done = false;
            slot.Timed = slot.TimedByDefault;
            if (slot.Slot.PreserveCooldownBetweenPhases && Array.Find(before, b => b.Slot.AbilityId == slot.Slot.AbilityId) is { } kept)
            {
                slot.ReadyAt = kept.ReadyAt;
                slot.Since = kept.Since;
                slot.Done = kept.Done;
            }
            else if (slot.Timed) slot.Start(now, Seconds(slot.Slot.InitialCooldown));
        }
        Decide(Context);
    }

    /// <summary>The phase's slot of <paramref name="abilityId"/> casts next (<see cref="EnemyRun.QueueAbility"/>).</summary>
    internal bool Queue(int abilityId)
    {
        if (_stopped || Array.Find(_slots, s => s.Slot.AbilityId == abilityId) is not { } slot) return false;
        if (!_queued.Contains(slot)) _queued.Add(slot);
        Decide(Context);
        return true;
    }

    /// <summary>The phase's slot of <paramref name="abilityId"/> casts by its timers, or no more (<see cref="EnemyRun.EnableAbility"/>).</summary>
    internal bool Enable(int abilityId, bool enabled)
    {
        if (_stopped || Array.Find(_slots, s => s.Slot.AbilityId == abilityId) is not { } slot) return false;
        slot.Timed = enabled;
        if (enabled)
        {
            slot.Done = false;
            slot.Start(Context.CurrentTime, Seconds(slot.Slot.InitialCooldown));
        }
        Decide(Context);
        return true;
    }

    /// <summary>No slot's timer runs until <see cref="Resume"/> (<see cref="EnemyRun.PauseTimers"/>).</summary>
    internal void Pause()
    {
        if (_stopped || _pausedAt != null) return;
        _pausedAt = Context.CurrentTime;
        _wake?.Cancel();
        _wake = null;
    }

    /// <summary>Each slot's timer runs on from where <see cref="Pause"/> held it.</summary>
    internal void Resume()
    {
        if (_stopped || _pausedAt is not { } at) return;
        _pausedAt = null;
        foreach (var slots in _phases.Values)
        {
            foreach (var slot in slots)
            {
                // A timer started in the pause runs from the pause's end.
                var from = slot.Since > at ? slot.Since : at;
                if (slot.ReadyAt > from) slot.ReadyAt += Context.CurrentTime - from;
            }
        }
        Decide(Context);
    }

    /// <summary>
    /// The enemy leaves combat: a cast in progress ends stopped (<see cref="EnemyRun.CastEnded"/>), the script hears it
    /// leave (<see cref="EnemyRun.LeftCombat"/>), and no slot casts again.
    /// </summary>
    internal void Stop()
    {
        if (_stopped) return;
        // No slot casts from here: the script's calls in the two events below cast nothing but CastNow.
        _stopped = true;
        _queued.Clear();
        _enemy.Interrupted -= _interrupted;
        _wake?.Cancel();
        _stop?.Cancel();
        _ccStop?.Cancel();
        _nextTick?.Cancel();
        _end?.Cancel();
        var casting = _casting;
        _casting = null;
        _channeling = false;
        _leaving = true;
        if (casting != null) _run.RaiseCastEnded(casting.Slot, completed: false);
        _run.RaiseLeftCombat();
        _leaving = false;
    }

    /// <summary>The phase's slot of <paramref name="abilityId"/> casts at once (<see cref="EnemyRun.CastNow"/>).</summary>
    internal bool CastNow(int abilityId)
    {
        if (_stopped && !_leaving || Array.Find(_slots, s => s.Slot.AbilityId == abilityId) is not { } slot) return false;
        var ctx = Context;
        // A cast in progress keeps its members.
        _held.Clear();
        _held.AddRange(_targets);
        PickTargets(ctx, slot.Slot);
        _enemy.RaiseSlotCast(ctx, slot.Slot, _targets);
        _enemy.RaiseSlotCastDone(ctx, slot.Slot);
        Hit(ctx, slot.Slot);
        _targets.Clear();
        _targets.AddRange(_held);
        return true;
    }

    private void Decide(SimulationContext ctx)
    {
        _wake?.Cancel();
        _wake = null;
        if (_stopped || _enemy.IsSleeping || _casting != null) return;
        if (_queued.Count > 0)
        {
            var queued = _queued[0];
            _queued.RemoveAt(0);
            Cast(ctx, queued);
            return;
        }
        if (_pausedAt != null) return;
        var now = ctx.CurrentTime;
        var next = SimTime.Infinite;
        SlotRun? best = null;
        foreach (var slot in _slots)
        {
            if (slot.Done || !slot.Timed || slot.Blocked) continue;
            // The slots are by priority: a ready slot of a lower priority than the best one found never casts first.
            if (best != null && slot.Slot.Priority < best.Slot.Priority) break;
            var at = slot.ReadyAt;
            if (!slot.Slot.AutoAttack && _paddingUntil > at) at = _paddingUntil;
            if (at <= now)
            {
                if (best == null || slot.ReadyAt < best.ReadyAt) best = slot;
                continue;
            }
            if (at < next) next = at;
        }
        if (best != null) Cast(ctx, best);
        else if (next != SimTime.Infinite) _wake = ctx.ScheduleAt(next, _decide, "Enemy ability ready");
    }

    private void Cast(SimulationContext ctx, SlotRun slot)
    {
        _casting = slot;
        PickTargets(ctx, slot.Slot);
        _enemy.RaiseSlotCast(ctx, slot.Slot, _targets);
        _run.RaiseCastStarted(slot.Slot);
        _committed = false;
        if (_script != null && _script.CommitsAtCastStart(slot.Slot)) Commit(ctx, slot);
        if (slot.Slot.CastTime > 0)
        {
            bool interruptible = slot.Slot.CastInterruptible == true;
            _enemy.BeginCast(ctx, slot.Name, Hasted(slot.Slot.CastTime), interruptible, _castDone);
            if (interruptible) RollStop(ctx, slot);
            RollCrowdControlStop(ctx, slot);
        }
        else CastDone(ctx);
    }

    // The ability's commit: the slot's cooldown starts. At the cast's end, unless the script has it at the cast's start.
    private void Commit(SimulationContext ctx, SlotRun slot)
    {
        _committed = true;
        var s = slot.Slot;
        if (s.Cooldown.IsDisabled) slot.Done = true;
        else
        {
            double cooldown = Seconds(s.Cooldown);
            if (s.AutoAttack) cooldown /= AutoAttackRate(ctx);
            // A slot with no cooldown, cast time or channel would cast again at the same time without end.
            if (cooldown <= 0 && s.CastTime <= 0 && s.ChannelTime <= 0) slot.Done = true;
            slot.Start(ctx.CurrentTime, cooldown);
        }
    }

    // The cast's end: the slot's cooldown and padding start, then its hits land or its channel starts.
    private void CastDone(SimulationContext ctx)
    {
        if (_casting is not { } slot) return;
        _stop?.Cancel();
        _stop = null;
        var s = slot.Slot;
        // A crowd control stop past the cast's time stops the channel after it.
        if (s.ChannelTime <= 0)
        {
            _ccStop?.Cancel();
            _ccStop = null;
        }
        _enemy.RaiseSlotCastDone(ctx, s);
        if (!_committed) Commit(ctx, slot);
        if (s.ChannelTime > 0)
        {
            _channeling = true;
            bool interruptible = s.ChannelInterruptible == true;
            _enemy.BeginCast(ctx, slot.Name, Hasted(s.ChannelTime), interruptible, _channelDone);
            if (s.ChannelTick > 0)
            {
                _ticksLeft = (int)Math.Floor(s.ChannelTime / s.ChannelTick + 1e-9);
                if (_ticksLeft > 0) ScheduleTick(ctx, Hasted(s.ChannelTick), slot.Name);
            }
            else Hit(ctx, s);
            if (interruptible) RollStop(ctx, slot);
            return;
        }
        Hit(ctx, s);
        Finish(ctx, slot);
    }

    // The ability runs on for its end delay after its hits, then ends: the script's, or else EnemyAbilityTuning's.
    private void Finish(SimulationContext ctx, SlotRun slot)
    {
        double delay = _script?.EndDelaySeconds(slot.Slot) ?? 0;
        if (delay <= 0) delay = ctx.EnemyTuning.EndDelaySeconds(slot.Slot.AbilityId);
        if (delay > 0) _end = ctx.Schedule(SimTime.FromSeconds(delay), _endDelayDone, slot.Name);
        else Ended(ctx, slot, completed: true);
    }

    private void EndDelayDone(SimulationContext ctx)
    {
        _end = null;
        if (_casting is { } slot) Ended(ctx, slot, completed: true);
    }

    /// <summary>
    /// The least and the most of <see cref="AutoAttackRate"/>. Binary: <c>minss</c> [0x148D2BAF0] 999 and <c>maxss</c>
    /// [0x147C0A0E8] 0.001 at 0x1451503DC.
    /// </summary>
    public const double MinAutoAttackRate = 0.001, MaxAutoAttackRate = 999;

    /// <summary>
    /// The enemy's auto attack rate: its auto attack's cooldown is divided by it as the cooldown starts. Binary: the creature
    /// AI's slot cooldown factor 0x145150280 is 1 / clamp(x, 0.001, 999) for an <c>AbilityType.AutoAttack</c> slot, x from
    /// 0x1450E0910 = the owner's Haste (1 at base) + its AttackSpeed − 1 for an ability with <c>ScaleTimeWithHaste</c> and
    /// <c>ScaleTimeWithAttackSpeed</c> (both true on <c>GA_FK_Elf_Duelist_AutoAttack</c>); the factor is read as the slot's
    /// timer starts, and nothing rescales a running cooldown. Logs: an auto attack of 2.5 s casts each 4.175 s under
    /// Al'zerac's Shackle's AttackSpeed 0.6 (2.505 / 0.6) and each 1.871 s under Blade of Cithrel's Enraged, Haste +0.35; Cithrel's
    /// Attack of 2.2 s casts each 1.703 s in its Enraged phase, Haste +0.3 (Cithrel's Fall fights). A living tank member's
    /// <see cref="TankMemberEffect.EnemyAttackSpeed"/> multiplies the AttackSpeed of an enemy with no crowd control immunity.
    /// </summary>
    private double AutoAttackRate(SimulationContext ctx)
    {
        double attackSpeed = _enemy.Auras.Fold(StatType.AttackSpeed, 1.0, ctx.CurrentTime);
        if (!_enemy.CrowdControlImmune && ctx.LivingTankMemberEffects() is { } member) attackSpeed *= member.EnemyAttackSpeed;
        return Math.Clamp(1 + Haste + attackSpeed - 1, MinAutoAttackRate, MaxAutoAttackRate);
    }

    /// <summary>The enemy's cast and channel seconds of <paramref name="seconds"/> at its <see cref="Haste"/>.</summary>
    private double Hasted(double seconds) => seconds / (1 + Haste);

    // The ability's end after its commit: its padding starts, and the enemy picks its next slot.
    private void Ended(SimulationContext ctx, SlotRun slot, bool completed)
    {
        var padding = ctx.CurrentTime + SimTime.FromSeconds(Seconds(slot.Slot.Padding));
        if (padding > _paddingUntil) _paddingUntil = padding;
        _casting = null;
        _channeling = false;
        _run.RaiseCastEnded(slot.Slot, completed);
        Decide(ctx);
    }

    private void Tick(SimulationContext ctx)
    {
        _nextTick = null;
        if (_casting is not { } slot) return;
        Hit(ctx, slot.Slot);
        if (--_ticksLeft > 0) ScheduleTick(ctx, Hasted(slot.Slot.ChannelTick), slot.Name);
    }

    private void ScheduleTick(SimulationContext ctx, double seconds, string name)
    {
        _nextTickAt = ctx.CurrentTime + SimTime.FromSeconds(seconds);
        _nextTick = ctx.ScheduleAt(_nextTickAt, _tick, name);
    }

    private void ChannelDone(SimulationContext ctx)
    {
        // A channel's last tick is at its end.
        if (_casting is not { } slot) return;
        if (_nextTick != null && _nextTickAt <= ctx.CurrentTime) Hit(ctx, slot.Slot);
        _nextTick?.Cancel();
        _nextTick = null;
        _stop?.Cancel();
        _stop = null;
        _ccStop?.Cancel();
        _ccStop = null;
        Finish(ctx, slot);
    }

    // The party's DPS heroes stop the cast at the ability's stop seconds, at its stop share; a living tank member that is not
    // the hero interrupts it at its InterruptSeconds, at its InterruptShare, when its interrupt is ready by then. The first of
    // the two stops it, and a roll that picks the tank member's interrupt starts the interrupt's cooldown at its time.
    private void RollStop(SimulationContext ctx, SlotRun slot)
    {
        double? at = null;
        double share = ctx.EnemyTuning.StopShare(slot.Slot.AbilityId);
        if (share > 0 && ctx.PartyRng.NextDouble() < share) at = ctx.EnemyTuning.StopSeconds(slot.Slot.AbilityId);
        if (ctx.LivingTankMemberEffects() is { InterruptShare: > 0 } member
            && ctx.CurrentTime + SimTime.FromSeconds(member.InterruptSeconds) >= ctx.TankMemberInterruptReadyAt
            && ctx.PartyRng.NextDouble() < member.InterruptShare
            && member.InterruptSeconds < (at ?? double.MaxValue))
        {
            at = member.InterruptSeconds;
            ctx.TankMemberInterruptReadyAt = ctx.CurrentTime + SimTime.FromSeconds(member.InterruptSeconds + member.InterruptCooldownSeconds);
        }
        if (at is { } seconds) _stop = ctx.Schedule(SimTime.FromSeconds(seconds), _partyStop, "Party stops the cast");
    }

    private void PartyStop(SimulationContext ctx)
    {
        _stop = null;
        if (_casting != null && _enemy.StopCastByParty(ctx)) Stopped(ctx);
    }

    // The party's crowd control stops the cast at the ability's crowd control stop seconds, at its share; an enemy immune to
    // crowd control is never stopped so.
    private void RollCrowdControlStop(SimulationContext ctx, SlotRun slot)
    {
        double share = ctx.EnemyTuning.CrowdControlStopShare(slot.Slot.AbilityId);
        if (share <= 0 || _enemy.CrowdControlImmune || ctx.PartyRng.NextDouble() >= share) return;
        _ccStop = ctx.Schedule(SimTime.FromSeconds(ctx.EnemyTuning.CrowdControlStopSeconds(slot.Slot.AbilityId)), _crowdControlStop,
            "Party's crowd control stops the cast");
    }

    private void CrowdControlStop(SimulationContext ctx)
    {
        _ccStop = null;
        if (_casting != null && _enemy.StopCastByParty(ctx, crowdControl: true)) Stopped(ctx, crowdControl: true);
    }

    /// <summary>
    /// The seconds to a slot's next cast after the party's crowd control stops it when the slot has no
    /// <see cref="CreatureAbilitySlot.CcCooldown"/>: <see cref="AiGlobals.DefaultCCCooldown"/>, the export's
    /// <c>Global.DefaultCCCooldown</c>, which the Ruinous Star's Erupt slot names as its CC cooldown. UNVERIFIED: no binary
    /// address read for a slot with none.
    /// </summary>
    public const double NoCcCooldownSeconds = AiGlobals.DefaultCCCooldown;

    // The cast in progress is interrupted, or stopped by crowd control: the slot is ready again after its interrupt cooldown
    // (its CC cooldown for crowd control), and the other slots wait out the interrupt padding.
    private void Stopped(SimulationContext ctx, bool crowdControl = false)
    {
        if (_casting is not { } slot) return;
        _stop?.Cancel();
        _stop = null;
        _ccStop?.Cancel();
        _ccStop = null;
        _nextTick?.Cancel();
        _nextTick = null;
        var now = ctx.CurrentTime;
        var cooldown = crowdControl ? slot.Slot.CcCooldown : slot.Slot.InterruptCooldown;
        double none = crowdControl ? NoCcCooldownSeconds : NoInterruptCooldownSeconds;
        var ready = now + SimTime.FromSeconds(cooldown.IsDisabled ? none : Seconds(cooldown));
        // A cast or channel stopped after its commit keeps the cooldown it started, if that ends later.
        if (_committed && !slot.Done && slot.ReadyAt > ready) ready = slot.ReadyAt;
        slot.ReadyAt = ready;
        slot.Since = now;
        slot.Done = false;
        var padding = now + SimTime.FromSeconds(InterruptPaddingSeconds);
        if (padding > _paddingUntil) _paddingUntil = padding;
        if (_channeling)
        {
            // The committed ability's own padding runs from its end as well.
            Ended(ctx, slot, completed: false);
            return;
        }
        _casting = null;
        _run.RaiseCastEnded(slot.Slot, completed: false);
        Decide(ctx);
    }

    /// <summary>The seconds of <paramref name="timer"/>: its value, a uniform roll in its range, or 0 when disabled.</summary>
    private double Seconds(SlotTimer timer) => timer.Kind switch
    {
        SlotTimerKind.Fixed => timer.Minimum,
        SlotTimerKind.Range => timer.Maximum > timer.Minimum
            ? timer.Minimum + (timer.Maximum - timer.Minimum) * Context.PartyRng.NextDouble()
            : timer.Minimum,
        _ => 0.0,
    };

    // ------------------------------------------------------------------ targets

    /// <summary>
    /// The members of a cast of <paramref name="slot"/> by its target rule, into <see cref="_targets"/>. An area ability
    /// (<see cref="CreatureAbilitySlot.Area"/> with a rule, or <see cref="CreatureTargetAcquisition.SphereAoe"/>, or an
    /// <see cref="CreatureAbilitySlot.Area"/> ability with no rule) keeps each picked member at
    /// <see cref="EnemyAbilityTuning.PickedHitShare"/> and adds each other living member at
    /// <see cref="EnemyAbilityTuning.HitShare"/> (<see cref="InArea"/>).
    /// </summary>
    private void PickTargets(SimulationContext ctx, CreatureAbilitySlot slot)
    {
        _targets.Clear();
        var rule = slot.Target;
        if (rule == null)
        {
            if (_script != null && _script.Members(_run, slot, _targets)) return;
            if (slot.Area) InArea(ctx, slot.AbilityId, ctx.ThreatTargetOf(_enemy));
            return;
        }
        switch (rule.Acquisition)
        {
            case CreatureTargetAcquisition.Self:
                return;
            case CreatureTargetAcquisition.SphereAoe:
                InArea(ctx, slot.AbilityId, ctx.ThreatTargetOf(_enemy));
                return;
            case CreatureTargetAcquisition.AllCharactersWithOfFaction:
            case CreatureTargetAcquisition.BossArea:
                Living(ctx, _targets);
                return;
        }
        ByRule(ctx, rule);
        if (slot.Area) AroundPicked(ctx, slot.AbilityId);
    }

    // The members of a selection rule, into _targets.
    private void ByRule(SimulationContext ctx, CreatureTargetRule rule)
    {
        var threat = ctx.ThreatTargetOf(_enemy);
        switch (rule.Selection)
        {
            case CreatureTargetSelection.Threat when rule.ThreatMode == CreatureThreatMode.ThreatSorted:
                if (threat != null) _targets.Add(threat);
                return;
            case CreatureTargetSelection.Threat:
                Living(ctx, _pool);
                _pool.Remove(threat!);
                if (_pool.Count == 0)
                {
                    if (threat != null) _targets.Add(threat);
                }
                else if (rule.ThreatMode == CreatureThreatMode.RandomPreferNonHighestThreat) TakeRandom(ctx, 1);
                else _targets.Add(_pool[0]);
                return;
            case CreatureTargetSelection.RandomActorSet:
            {
                Living(ctx, _pool);
                int min = Math.Max(0, rule.MinTargets), max = Math.Max(min, rule.MaxTargets);
                int count = min + (int)(ctx.PartyRng.NextDouble() * (max - min + 1));
                TakeRandom(ctx, Math.Min(count, max));
                return;
            }
            case CreatureTargetSelection.FurthestActorSet:
            case CreatureTargetSelection.ClosestActorSet:
            {
                bool melee = rule.Selection == CreatureTargetSelection.ClosestActorSet;
                Living(ctx, _pool);
                _pool.RemoveAll(m => m.Record.Melee != melee);
                TakeRandom(ctx, Math.Max(1, rule.MaxTargets));
                return;
            }
            case CreatureTargetSelection.RemainingHealthActorSet:
            {
                Living(ctx, _pool);
                if (rule.HealthOrder == CreatureHealthOrder.LeastHealthLeft) _pool.Sort((a, b) => a.Health.Share.CompareTo(b.Health.Share));
                else _pool.Sort((a, b) => b.Health.Share.CompareTo(a.Health.Share));
                for (int i = 0; i < _pool.Count && i < Math.Max(1, rule.MaxTargets); i++) _targets.Add(_pool[i]);
                return;
            }
            case CreatureTargetSelection.RandomPreferRoleActorSet:
                Living(ctx, _pool);
                if (_pool.Any(m => m.Spec.Role == rule.PreferredRole)) _pool.RemoveAll(m => m.Spec.Role != rule.PreferredRole);
                TakeRandom(ctx, 1);
                return;
            case CreatureTargetSelection.RandomPreferTagActorSet:
                // No member has an asset tag a rule prefers: the selections of the game data name none.
                Living(ctx, _pool);
                TakeRandom(ctx, 1);
                return;
            default:
                if (threat != null) _targets.Add(threat);
                return;
        }
    }

    // An area ability with no rule: the threat target at the ability's picked hit share, and each other living member at its
    // hit share. With no picked hit share set, the threat target is one of the others.
    private void InArea(SimulationContext ctx, int abilityId, PartyMember? threat)
    {
        var tuning = ctx.EnemyTuning;
        double share = tuning.HitShare(abilityId);
        double? pickedShare = tuning.PickedHitShare(abilityId);
        if (pickedShare == null) threat = null;
        double picked = pickedShare ?? share;
        foreach (var member in ctx.Party)
        {
            if (member.Health.IsDead) continue;
            double chance = member == threat ? picked : share;
            if (chance >= 1 || ctx.PartyRng.NextDouble() < chance) _targets.Add(member);
        }
    }

    // An area ability with a rule, its rule's members picked: each at the ability's picked hit share, then each other living
    // member at its hit share where one is set.
    private void AroundPicked(SimulationContext ctx, int abilityId)
    {
        var tuning = ctx.EnemyTuning;
        _picked.Clear();
        _picked.AddRange(_targets);
        if (tuning.PickedHitShare(abilityId) is { } picked && picked < 1)
        {
            _targets.Clear();
            foreach (var member in _picked)
            {
                if (ctx.PartyRng.NextDouble() < picked) _targets.Add(member);
            }
        }
        if (!tuning.HasHitShare(abilityId)) return;
        double share = tuning.HitShare(abilityId);
        Living(ctx, _pool);
        foreach (var member in _pool)
        {
            if (_picked.Contains(member)) continue;
            if (share >= 1 || ctx.PartyRng.NextDouble() < share) _targets.Add(member);
        }
    }

    private static void Living(SimulationContext ctx, List<PartyMember> into)
    {
        into.Clear();
        foreach (var member in ctx.Party)
        {
            if (!member.Health.IsDead) into.Add(member);
        }
    }

    // Up to count members of the pool, drawn without repeats.
    private void TakeRandom(SimulationContext ctx, int count)
    {
        for (int i = 0; i < count && _pool.Count > 0; i++)
        {
            int pick = Math.Min(_pool.Count - 1, (int)(ctx.PartyRng.NextDouble() * _pool.Count));
            _targets.Add(_pool[pick]);
            _pool[pick] = _pool[^1];
            _pool.RemoveAt(_pool.Count - 1);
        }
    }

    // ------------------------------------------------------------------ hits

    /// <summary>
    /// A hit's raw amount before its spread: the coefficient × the creature's attribute × the difficulty's
    /// <see cref="DifficultyLevel.Damage"/> under <see cref="EffectCalculationFlags.DifficultyMultipliers"/> × the enemy's
    /// <see cref="EnemyTarget.DamageScale"/>. 0 for a hit with no coefficient or of a share of health.
    /// </summary>
    public static double RawAmount(CreatureAbilityHit hit, CodexCreature creature, DifficultyLevel difficulty, double damageScale)
    {
        if (hit.Coefficient is not { } coefficient) return 0.0;
        double attribute = hit.Attribute switch
        {
            CreatureAttribute.Strength => creature.Strength,
            CreatureAttribute.Agility => creature.Agility,
            CreatureAttribute.Intellect => creature.Intellect,
            CreatureAttribute.PrimaryAttribute => Math.Max(creature.Strength, Math.Max(creature.Agility, creature.Intellect)),
            _ => 0.0,
        };
        var flags = hit.Preset?.Flags ?? EffectCalculationFlags.None;
        double scale = (flags & EffectCalculationFlags.DifficultyMultipliers) != 0 ? difficulty.Damage : 1.0;
        return coefficient * attribute * scale * damageScale;
    }

    // The enemy's damage scale, times a living tank member's EnemyDamageScale.
    private double DamageScale(SimulationContext ctx) =>
        _enemy.DamageScale(ctx.CurrentTime) * (ctx.LivingTankMemberEffects()?.EnemyDamageScale ?? 1.0);

    private void Hit(SimulationContext ctx, CreatureAbilitySlot slot)
    {
        string name = slot.AbilityName ?? $"Ability {slot.AbilityId}";
        bool listened = _enemy.HasSlotHit;
        int living = 0;
        foreach (var member in _targets) if (!member.Health.IsDead) living++;
        foreach (var member in _targets)
        {
            if (member.Health.IsDead || !member.TakesDamage && !listened) continue;
            foreach (var hit in slot.Hits)
            {
                if (hit.Healing) continue;
                if (!Lands(ctx, slot.AbilityId, hit.EffectId)) continue;
                double raw = RawAmount(hit, _creature, _difficulty, DamageScale(ctx));
                if (_script != null) raw /= _script.HitDivisor(slot, hit, living);
                if (raw <= 0) continue;
                if (listened) _enemy.RaiseSlotHit(ctx, slot, member, hit, raw);
                if (!member.TakesDamage) continue;
                var flags = hit.Preset?.Flags ?? EffectCalculationFlags.None;
                double spread = hit.Spread ?? hit.Preset?.DefaultSpread ?? 0.0;
                var school = hit.School ?? DamageSchool.Physical;
                if (hit.Period is > 0 && hit.Duration is > 0)
                {
                    _periodic ??= new();
                    var key = (member, hit.EffectId);
                    if (!_periodic.TryGetValue(key, out var periodic)) _periodic[key] = periodic = new PeriodicHit(member);
                    periodic.Apply(ctx, new IncomingHit(_enemy, slot.AbilityId, name, raw, school, flags, Periodic: true), spread,
                        hit.Period.Value, hit.Duration.Value, Math.Max(1, hit.MaxStacks ?? 1));
                    continue;
                }
                ctx.DealDamageTo(member, new IncomingHit(_enemy, slot.AbilityId, name, raw * ctx.Outcomes.RollIncomingSpread(spread, ctx), school, flags));
            }
            if (!member.TakesDamage || member.Health.IsDead) continue;
            foreach (var effect in slot.Applies) Apply(ctx, slot.AbilityId, member, effect);
        }
    }

    // True when an effect of the slot lands on a member: always at an effect share of 1, never at 0, else a roll on PartyRng.
    private static bool Lands(SimulationContext ctx, int abilityId, int effectId)
    {
        double share = ctx.EnemyTuning.EffectShare(abilityId, effectId);
        return share >= 1 || share > 0 && ctx.PartyRng.NextDouble() < share;
    }

    // An effect the ability applies on a member it hit: a stun of the hero, and an aura of its modifiers.
    private static void Apply(SimulationContext ctx, int abilityId, PartyMember member, CreatureAbilityEffect effect)
    {
        if (!Lands(ctx, abilityId, effect.Id)) return;
        if ((effect.Tags & CreatureEffectTags.Stun) != 0 && member.IsHero && effect.Duration is > 0) ctx.StunHero(effect.Duration.Value);
        if (AuraOf(effect) is { } aura) member.Actor.Auras.Apply(aura, ctx.CurrentTime);
    }

    private static readonly ConcurrentDictionary<int, AuraDef?> Auras = new();

    /// <summary>
    /// The aura of <paramref name="effect"/>'s modifiers of a <see cref="StatType"/> attribute, per stack: game data op
    /// <c>Multiplicitive</c> is <see cref="ModifierOp.MultiplyAdditive"/>, <c>MultiplyCompound</c> is
    /// <see cref="ModifierOp.MultiplyCompound"/>, any other <see cref="ModifierOp.Additive"/>. Null for an effect with none.
    /// </summary>
    public static AuraDef? AuraOf(CreatureAbilityEffect effect) => Auras.GetOrAdd(effect.Id, _ =>
    {
        var modifiers = new List<StatModifier>();
        foreach (var m in effect.Modifiers)
        {
            if (!Enum.TryParse<StatType>(m.Attribute, out var type)) continue;
            var op = m.Operation switch
            {
                "Multiplicitive" => ModifierOp.MultiplyAdditive,
                "MultiplyCompound" => ModifierOp.MultiplyCompound,
                _ => ModifierOp.Additive,
            };
            modifiers.Add(new StatModifier(type, m.Value, op));
        }
        return modifiers.Count == 0 ? null
            : AuraDef.Effect(effect.Name ?? $"Effect {effect.Id}", effect.Id, effect.Duration ?? 0, Math.Max(1, effect.MaxStacks ?? 1), [.. modifiers]);
    });

    /// <summary>One slot of the enemy: its next ready time, and whether it is spent (a slot with no cooldown, cast once).</summary>
    private sealed class SlotRun(CreatureAbilitySlot slot)
    {
        public readonly CreatureAbilitySlot Slot = slot;
        public readonly string Name = slot.AbilityName ?? $"Ability {slot.AbilityId}";
        /// <summary>True for a slot that casts by its timers as its phase begins.</summary>
        public readonly bool TimedByDefault = slot.Activation == CreatureActivation.TimerBased && slot.EnabledByDefault;
        public SimTime ReadyAt;
        /// <summary>The start of the timer <see cref="ReadyAt"/> ends.</summary>
        public SimTime Since;
        public bool Done;
        /// <summary>True while a script blocks the slot (<see cref="EnemyRun.BlockAbility"/>).</summary>
        public bool Blocked;

        /// <summary>The slot's timer of <paramref name="seconds"/> starts at <paramref name="now"/>.</summary>
        public void Start(SimTime now, double seconds)
        {
            Since = now;
            ReadyAt = now + SimTime.FromSeconds(seconds);
        }

        /// <summary>True while the slot casts by its timers; a script enables and disables it.</summary>
        public bool Timed = slot.Activation == CreatureActivation.TimerBased && slot.EnabledByDefault;
    }

    /// <summary>
    /// A periodic hit of the enemy's on one member: its stacks, up to the effect's most, tick by its period for its
    /// duration from its last application, each tick the raw amount × the stacks with its own spread roll.
    /// </summary>
    private sealed class PeriodicHit(PartyMember member)
    {
        private IncomingHit _hit;
        private double _spread, _period;
        private int _stacks;
        private SimTime _end;
        private ScheduledEvent? _next;
        private Action<SimulationContext>? _tick;

        public void Apply(SimulationContext ctx, IncomingHit hit, double spread, double period, double duration, int maxStacks)
        {
            _hit = hit;
            _spread = spread;
            _period = period;
            _stacks = _next == null ? 1 : Math.Min(maxStacks, _stacks + 1);
            _end = ctx.CurrentTime + SimTime.FromSeconds(duration);
            _tick ??= Tick;
            if (_next == null) _next = ctx.Schedule(SimTime.FromSeconds(period), _tick, hit.AbilityName);
        }

        private void Tick(SimulationContext ctx)
        {
            _next = null;
            if (member.Health.IsDead) return;
            ctx.DealDamageTo(member, _hit with { Amount = _hit.Amount * _stacks * ctx.Outcomes.RollIncomingSpread(_spread, ctx) });
            var next = ctx.CurrentTime + SimTime.FromSeconds(_period);
            if (next <= _end + SimTime.FromMilliseconds(1)) _next = ctx.ScheduleAt(next, _tick!, _hit.AbilityName);
        }
    }
}
