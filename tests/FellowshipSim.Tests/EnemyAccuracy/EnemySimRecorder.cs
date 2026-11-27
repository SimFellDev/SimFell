using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// The sim's side of the measure: each fight's enemy casts and hits, from the heroes it is attached to
/// (<see cref="Attach"/>, the simulator's hero factory). It listens to each fight's enemies as they enter
/// (<see cref="SimulationContext.EnemySpawned"/>) and draws no roll, so a fight is the same with and without it.
/// <list type="bullet">
/// <item>An enemy's first event is its entry into combat, and its time in combat runs to its death or the fight's end.</item>
/// <item>A cast is a slot's cast at its end (<see cref="EnemyTarget.SlotCastDone"/>), at the log's <c>cast</c> event.
/// A cast with a cast time is begun at <see cref="EnemyTarget.SlotCast"/>. It is stopped when the enemy's cast ends
/// before its time: by the hero's interrupt (<see cref="EnemyTarget.Interrupted"/>), the tank's, or else by the party's
/// DPS heroes (<see cref="EnemyAbilityTuning.StopShare"/>).</item>
/// <item>A cast's members are those its rule picked. A completed cast of a slot with a damaging hit that picked a member
/// counts its members, as the log's hit groups do: a cast that picked none counts in neither.</item>
/// <item>A hit is each <see cref="EnemyTarget.SlotHit"/>, its unmitigated amount the raw amount, on every member it
/// picked whether that member takes damage or not. A periodic hit's application is one sample of the hit size and its
/// <see cref="CreatureAbilityHit.Duration"/> over <see cref="CreatureAbilityHit.Period"/> ticks of its hits and damage.</item>
/// </list>
/// The recorder's tally is the merge of each hero's (<see cref="Finish"/>); each hero fights on one thread at a time.
/// </summary>
public sealed class EnemySimRecorder
{
    private readonly List<HeroFights> _heroes = [];

    /// <summary>Returns <paramref name="hero"/>, whose fights are recorded from now on.</summary>
    public Hero Attach(Hero hero)
    {
        var fights = new HeroFights();
        lock (_heroes) _heroes.Add(fights);
        hero.FightBegun += fights.Begin;
        return hero;
    }

    /// <summary>The fights recorded, merged; the recorder starts over.</summary>
    public EnemySideTally Finish()
    {
        var side = new EnemySideTally();
        lock (_heroes)
        {
            foreach (var hero in _heroes)
            {
                hero.Close();
                side.Add(hero.Tally);
                hero.Tally = new EnemySideTally();
            }
        }
        return side;
    }

    /// <summary>One hero's fights, one after another: the fight in progress and the tally of those before.</summary>
    private sealed class HeroFights
    {
        public EnemySideTally Tally = new();
        private SimulationContext? _ctx;
        private readonly Dictionary<EnemyTarget, Enemy> _enemies = new(ReferenceEqualityComparer.Instance);

        public void Begin(SimulationContext ctx)
        {
            Close();
            _ctx = ctx;
            ctx.EnemySpawned += Spawned;
            ctx.EnemyDemising += Demising;
        }

        // The fight in progress ends at its context's time: each enemy still in combat leaves.
        public void Close()
        {
            if (_ctx is not { } ctx) return;
            foreach (var enemy in _enemies.Values) enemy.Leave(ctx.CurrentTime.TotalSeconds);
            _enemies.Clear();
            _ctx = null;
        }

        private void Spawned(EnemyTarget target)
        {
            var enemy = new Enemy(this, target, _ctx!.CurrentTime.TotalSeconds);
            _enemies[target] = enemy;
            target.SlotCast += enemy.SlotCast;
            target.SlotCastDone += enemy.SlotCastDone;
            target.SlotHit += enemy.SlotHit;
            target.CastChanged += enemy.CastChanged;
            target.Interrupted += enemy.Interrupted;
        }

        private void Demising(SimulationContext ctx, EnemyTarget target)
        {
            if (_enemies.TryGetValue(target, out var enemy)) enemy.Leave(ctx.CurrentTime.TotalSeconds);
        }

        /// <summary>One enemy of the fight: its entry, its cast in progress and its last cast of each ability.</summary>
        private sealed class Enemy(HeroFights fights, EnemyTarget self, double entered)
        {
            private EnemyCreatureTally? _creature;
            private CodexCreature? _of;
            private bool _gone;
            private readonly Dictionary<int, double> _lastCast = [];
            private EnemyAbilityTally? _pending;
            private int _pendingMembers;
            private bool _pendingHasCastTime;
            // The last cast stopped, at its time: the hero's interrupt raises Interrupted right after the cast's end.
            private EnemyAbilityTally? _lastStop;
            private double _lastStopAt;

            private EnemyAbilityTally? Row(EnemyTarget target, CreatureAbilitySlot slot)
            {
                if (target.Creature is not { } creature) return null;
                if (!ReferenceEquals(creature, _of))
                {
                    _of = creature;
                    _creature = fights.Tally.Creature(creature.Id, creature.Name);
                }
                if (_creature!.Abilities.TryGetValue(slot.AbilityId, out var row)) return row;
                row = _creature.Ability(slot.AbilityId, slot.AbilityName ?? $"Ability {slot.AbilityId}");
                row.HasSlot = true;
                row.Class = EnemySlotMap.ClassOf(slot);
                return row;
            }

            public void SlotCast(SimulationContext ctx, EnemyTarget target, CreatureAbilitySlot slot, IReadOnlyList<PartyMember> members)
            {
                _pending = Row(target, slot);
                _pendingMembers = members.Count;
                _pendingHasCastTime = slot.CastTime > 0;
            }

            public void SlotCastDone(SimulationContext ctx, EnemyTarget target, CreatureAbilitySlot slot)
            {
                if (Row(target, slot) is not { } row) return;
                double now = ctx.CurrentTime.TotalSeconds;
                row.Casts++;
                if (slot.AutoAttack && !target.CrowdControlImmune)
                {
                    _creature!.AutoCasts++;
                    if (target.Auras.Fold(StatType.AttackSpeed, 1.0, ctx.CurrentTime) < 1) _creature.SlowedAutoCasts++;
                }
                if (_lastCast.TryGetValue(slot.AbilityId, out double last)) row.Intervals.Add(now - last);
                else row.FirstCasts.Add(now - entered);
                _lastCast[slot.AbilityId] = now;
                if (ReferenceEquals(row, _pending))
                {
                    if (_pendingHasCastTime) row.Begun++;
                    // As the log's hit groups: a cast that hit no member has no group.
                    if (_pendingMembers > 0 && slot.Hits.Any(h => !h.Healing && h.Coefficient is > 0))
                    {
                        row.HitCasts++;
                        row.HitCastMembers += _pendingMembers;
                    }
                }
                _pending = null;
            }

            public void SlotHit(SimulationContext ctx, EnemyTarget target, CreatureAbilitySlot slot, PartyMember member, CreatureAbilityHit hit, double raw)
            {
                if (Row(target, slot) is not { } row) return;
                int role = (int)member.Spec.Role;
                if (hit.Period is > 0 && hit.Duration is > 0)
                {
                    int ticks = Math.Max(1, (int)Math.Floor(hit.Duration.Value / hit.Period.Value + 1e-9));
                    row.Hits += ticks;
                    row.RoleHits[role] += ticks;
                    row.PeriodicHits.Add(raw);
                    row.RoleUnmitigated[role] += raw * ticks;
                    return;
                }
                row.Hits++;
                row.RoleHits[role]++;
                row.DirectHits.Add(raw);
                row.RoleUnmitigated[role] += raw;
            }

            public void CastChanged(SimulationContext ctx, EnemyTarget target)
            {
                if (target.IsCasting || _pending is not { } row || !_pendingHasCastTime) return;
                if (ctx.CurrentTime >= target.CastEnd) return;
                // Stopped before its end: by the party's crowd control, or by the party's DPS heroes unless the hero's interrupt
                // follows at once.
                double now = ctx.CurrentTime.TotalSeconds;
                row.Begun++;
                row.Stopped++;
                if (target.CastStoppedByCrowdControl)
                {
                    row.CrowdControlStopped++;
                    _pending = null;
                    return;
                }
                row.DpsStopped++;
                row.DpsStopSeconds.Add(now - target.CastStart.TotalSeconds);
                (_lastStop, _lastStopAt) = (row, now);
                _pending = null;
            }

            public void Interrupted(SimulationContext ctx, EnemyTarget target)
            {
                if (_lastStop is not { } row || _lastStopAt != ctx.CurrentTime.TotalSeconds) return;
                row.DpsStopped--;
                row.DpsStopSeconds.RemoveAt(row.DpsStopSeconds.Count - 1);
                _lastStop = null;
            }

            public void Leave(double now)
            {
                if (_gone) return;
                _gone = true;
                if (self.Creature is { } creature) fights.Tally.Creature(creature.Id, creature.Name).Seconds += now - entered;
            }
        }
    }
}
