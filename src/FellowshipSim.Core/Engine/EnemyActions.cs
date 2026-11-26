using System.Collections.Concurrent;
using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// One enemy's casts of its creature's ability slots at the party (<see cref="SimulationContext.StartEnemyActions"/>):
/// <list type="bullet">
/// <item>The slots in use are those of phase <see cref="DefaultCombatPhase"/> with activation
/// <see cref="CreatureActivation.TimerBased"/>, <see cref="CreatureAbilitySlot.EnabledByDefault"/> and a
/// <see cref="CreatureAbilitySlot.DifficultyUnlocked"/> at or under the enemy's difficulty. Each starts its
/// <see cref="CreatureAbilitySlot.InitialCooldown"/> as the enemy enters combat; a disabled one is ready at once (the auto
/// attacks' first casts are at +0.0 s of an enemy's first logged event in the Cithrel's Fall, Wraithtide Vault and Urrak
/// Markets whole-fight files).</item>
/// <item>With no cast in progress, the enemy casts its ready slot of the highest <see cref="CreatureAbilitySlot.Priority"/>,
/// and of those the one ready first (binary: the candidates' sort predicate 0x145147D90 orders by priority, then by the
/// last commit time plus the drawn timer; nothing is chosen while a slot is active, 0x14514D71A). The game has no order for
/// slots tied on both; the first of the creature's slots casts. The target rule picks the members as the cast starts (the
/// begincast target is the cast target in 24 of 24 Crush Armor casts).</item>
/// <item>A slot's <see cref="CreatureAbilitySlot.Cooldown"/> starts at the cast's end, before its channel (Slicing Blades,
/// ability 737: cast end to next begincast 25.00 s or more in the 10 Cithrel's Fall fights, 153 of 364 within 25.00 to
/// 25.25 s; Crush Armor 18.00 s). A slot with a disabled cooldown casts once (binary: OnAbilityEnded sets the slot Disabled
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
/// <see cref="EnemyAbilityTuning.StopSeconds"/> into it.</item>
/// <item>Each hit goes to each member picked with <see cref="PartyMember.TakesDamage"/> true, at the cast's end, or at each
/// <see cref="CreatureAbilitySlot.ChannelTick"/> of its channel.</item>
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
    private readonly SlotRun[] _slots;
    private readonly List<PartyMember> _targets = [];
    private readonly List<PartyMember> _pool = [];
    private readonly Action<SimulationContext> _decide, _castDone, _channelDone, _tick, _partyStop;
    private readonly Action<SimulationContext, EnemyTarget> _interrupted;
    private Dictionary<(PartyMember, int), PeriodicHit>? _periodic;
    private SimTime _paddingUntil;
    private SlotRun? _casting;
    private ScheduledEvent? _wake, _stop, _nextTick;
    private SimTime _nextTickAt;
    private int _ticksLeft;
    private bool _stopped, _channeling;

    internal EnemyActions(SimulationContext ctx, EnemyTarget enemy, CodexCreature creature, DifficultyLevel difficulty)
    {
        Context = ctx;
        _enemy = enemy;
        _creature = creature;
        _difficulty = difficulty;
        _slots = [.. creature.Abilities.Where(s => InUse(s, difficulty.Difficulty)).Select((s, i) => (Slot: s, Order: i))
            .OrderByDescending(x => x.Slot.Priority).ThenBy(x => x.Order).Select(x => new SlotRun(x.Slot))];
        _decide = Decide;
        _castDone = CastDone;
        _channelDone = ChannelDone;
        _tick = Tick;
        _partyStop = PartyStop;
        _interrupted = (c, _) => Stopped(c);
    }

    /// <summary>True for a slot an enemy at <paramref name="difficulty"/> casts by its timers.</summary>
    public static bool InUse(CreatureAbilitySlot slot, int difficulty) =>
        slot.PhaseTag == DefaultCombatPhase && slot.Activation == CreatureActivation.TimerBased && slot.EnabledByDefault
        && slot.DifficultyUnlocked <= difficulty && slot.Cooldown.Kind != SlotTimerKind.Calculation;

    /// <summary>True when the enemy has a slot to cast.</summary>
    internal bool HasSlots => _slots.Length > 0;

    /// <summary>The enemy enters combat: each slot starts its initial cooldown.</summary>
    internal void Start()
    {
        _enemy.Interrupted += _interrupted;
        var now = Context.CurrentTime;
        foreach (var slot in _slots) slot.ReadyAt = now + SimTime.FromSeconds(Seconds(slot.Slot.InitialCooldown));
        Decide(Context);
    }

    /// <summary>The enemy leaves combat: no slot casts again.</summary>
    internal void Stop()
    {
        _stopped = true;
        _enemy.Interrupted -= _interrupted;
        _wake?.Cancel();
        _stop?.Cancel();
        _nextTick?.Cancel();
        _casting = null;
        _channeling = false;
    }

    private void Decide(SimulationContext ctx)
    {
        _wake?.Cancel();
        _wake = null;
        if (_stopped || _enemy.IsSleeping || _casting != null) return;
        var now = ctx.CurrentTime;
        var next = SimTime.Infinite;
        SlotRun? best = null;
        foreach (var slot in _slots)
        {
            if (slot.Done) continue;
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
        if (slot.Slot.CastTime > 0)
        {
            bool interruptible = slot.Slot.CastInterruptible == true;
            _enemy.BeginCast(ctx, slot.Name, slot.Slot.CastTime, interruptible, _castDone);
            if (interruptible) RollStop(ctx, slot);
        }
        else CastDone(ctx);
    }

    // The cast's end: the slot's cooldown and padding start, then its hits land or its channel starts.
    private void CastDone(SimulationContext ctx)
    {
        if (_casting is not { } slot) return;
        _stop?.Cancel();
        _stop = null;
        var now = ctx.CurrentTime;
        var s = slot.Slot;
        _enemy.RaiseSlotCastDone(ctx, s);
        if (s.Cooldown.IsDisabled) slot.Done = true;
        else
        {
            double cooldown = Seconds(s.Cooldown);
            // A slot with no cooldown, cast time or channel would cast again at the same time without end.
            if (cooldown <= 0 && s.CastTime <= 0 && s.ChannelTime <= 0) slot.Done = true;
            slot.ReadyAt = now + SimTime.FromSeconds(cooldown);
        }
        if (s.ChannelTime > 0)
        {
            _channeling = true;
            bool interruptible = s.ChannelInterruptible == true;
            _enemy.BeginCast(ctx, slot.Name, s.ChannelTime, interruptible, _channelDone);
            if (s.ChannelTick > 0)
            {
                _ticksLeft = (int)Math.Floor(s.ChannelTime / s.ChannelTick + 1e-9);
                if (_ticksLeft > 0) ScheduleTick(ctx, s.ChannelTick, slot.Name);
            }
            else Hit(ctx, s);
            if (interruptible) RollStop(ctx, slot);
            return;
        }
        Hit(ctx, s);
        Ended(ctx, slot);
    }

    // The ability's end after its commit: its padding starts, and the enemy picks its next slot.
    private void Ended(SimulationContext ctx, SlotRun slot)
    {
        var padding = ctx.CurrentTime + SimTime.FromSeconds(Seconds(slot.Slot.Padding));
        if (padding > _paddingUntil) _paddingUntil = padding;
        _casting = null;
        _channeling = false;
        Decide(ctx);
    }

    private void Tick(SimulationContext ctx)
    {
        _nextTick = null;
        if (_casting is not { } slot) return;
        Hit(ctx, slot.Slot);
        if (--_ticksLeft > 0) ScheduleTick(ctx, slot.Slot.ChannelTick, slot.Name);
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
        Ended(ctx, slot);
    }

    // The party's DPS heroes stop the cast at the ability's stop seconds, at its stop share.
    private void RollStop(SimulationContext ctx, SlotRun slot)
    {
        double share = ctx.EnemyTuning.StopShare(slot.Slot.AbilityId);
        if (share <= 0 || ctx.PartyRng.NextDouble() >= share) return;
        _stop = ctx.Schedule(SimTime.FromSeconds(ctx.EnemyTuning.StopSeconds(slot.Slot.AbilityId)), _partyStop, "Party stops the cast");
    }

    private void PartyStop(SimulationContext ctx)
    {
        _stop = null;
        if (_casting != null && _enemy.StopCastByParty(ctx)) Stopped(ctx);
    }

    // The cast in progress is interrupted: the slot is ready again after its interrupt cooldown, and the other slots wait
    // out the interrupt padding.
    private void Stopped(SimulationContext ctx)
    {
        if (_casting is not { } slot) return;
        _stop?.Cancel();
        _stop = null;
        _nextTick?.Cancel();
        _nextTick = null;
        var now = ctx.CurrentTime;
        var cooldown = slot.Slot.InterruptCooldown;
        var ready = now + SimTime.FromSeconds(cooldown.IsDisabled ? NoInterruptCooldownSeconds : Seconds(cooldown));
        // A channel stopped after its cast's commit keeps the cooldown it started, if that ends later.
        if (_channeling && !slot.Done && slot.ReadyAt > ready) ready = slot.ReadyAt;
        slot.ReadyAt = ready;
        slot.Done = false;
        var padding = now + SimTime.FromSeconds(InterruptPaddingSeconds);
        if (padding > _paddingUntil) _paddingUntil = padding;
        if (_channeling)
        {
            // The committed ability's own padding runs from its end as well.
            Ended(ctx, slot);
            return;
        }
        _casting = null;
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

    /// <summary>The members of a cast of <paramref name="slot"/> by its target rule, into <see cref="_targets"/>.</summary>
    private void PickTargets(SimulationContext ctx, CreatureAbilitySlot slot)
    {
        _targets.Clear();
        var rule = slot.Target;
        if (rule == null)
        {
            if (slot.Area) InArea(ctx, slot.AbilityId);
            return;
        }
        switch (rule.Acquisition)
        {
            case CreatureTargetAcquisition.Self:
                return;
            case CreatureTargetAcquisition.SphereAoe:
                InArea(ctx, slot.AbilityId);
                return;
            case CreatureTargetAcquisition.AllCharactersWithOfFaction:
            case CreatureTargetAcquisition.BossArea:
                Living(ctx, _targets);
                return;
        }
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

    // Each living member, at the ability's hit share.
    private void InArea(SimulationContext ctx, int abilityId)
    {
        double share = ctx.EnemyTuning.HitShare(abilityId);
        foreach (var member in ctx.Party)
        {
            if (member.Health.IsDead) continue;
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

    private void Hit(SimulationContext ctx, CreatureAbilitySlot slot)
    {
        string name = slot.AbilityName ?? $"Ability {slot.AbilityId}";
        bool listened = _enemy.HasSlotHit;
        foreach (var member in _targets)
        {
            if (member.Health.IsDead || !member.TakesDamage && !listened) continue;
            foreach (var hit in slot.Hits)
            {
                if (hit.Healing) continue;
                double raw = RawAmount(hit, _creature, _difficulty, _enemy.DamageScale(ctx.CurrentTime));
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
            foreach (var effect in slot.Applies) Apply(ctx, member, effect);
        }
    }

    // An effect the ability applies on a member it hit: a stun of the hero, and an aura of its modifiers.
    private static void Apply(SimulationContext ctx, PartyMember member, CreatureAbilityEffect effect)
    {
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
        public SimTime ReadyAt;
        public bool Done;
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
