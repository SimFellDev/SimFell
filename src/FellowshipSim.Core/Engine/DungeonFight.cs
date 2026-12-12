using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;

namespace FellowshipSim.Core.Engine;

internal sealed class DungeonFight
{
    private const int FirstPullEnemyId = 1001;

    private readonly Hero _hero;
    private readonly SimulationContext _ctx;
    private readonly DungeonProfile _dungeon;
    private readonly double _varianceScale;
    private readonly Func<SimTime, Func<bool>, bool> _act;
    private readonly IReadOnlyList<RunPlan> _plans;
    private readonly Dictionary<DungeonPull, int> _enemyIds = new(ReferenceEqualityComparer.Instance);
    private readonly SimTime _limit;
    private readonly Dictionary<EnemyTarget, Arrival> _arrivals = new(ReferenceEqualityComparer.Instance);
    private readonly Func<bool> _noEnemy, _enemyInCombat;

    private int _run;
    private RunState? _current;
    private bool _bossAuras = true;
    private SimTime _bossSince = SimTime.Infinite;
    private double _targetSeconds, _bossSeconds;
    private SimTime _downtimeEnd;
    private readonly AffixRun _affixes;
    private bool _inCombat, _bossFight;
    private readonly int _affixEnemyId;
    private readonly bool _partyRules;
    private readonly Action<PartyMember, SimulationContext> _memberDied;
    private bool _wiped;
    private ScheduledEvent? _revival;
    private int _affixSlot = 1;
    private readonly DamagePatternRun? _pattern;

    public DungeonFight(Hero hero, SimulationContext ctx, DungeonProfile dungeon, double varianceScale, Func<SimTime, Func<bool>, bool> act,
        bool incomingDamage = false, DamagePattern? pattern = null)
    {
        _hero = hero;
        _ctx = ctx;
        _dungeon = dungeon;
        _varianceScale = varianceScale;
        _act = act;
        _limit = SimTime.FromSeconds(dungeon.TimeLimitSeconds);
        var order = dungeon.RunOrder() ?? throw new ArgumentException(dungeon.Problem() ?? "The pulls refer to each other in a circle.", nameof(dungeon));
        _plans = order.Select(root => new RunPlan(root, dungeon.RunMembers(root), varianceScale)).ToList();
        for (var i = 0; i < dungeon.Pulls.Count; i++) _enemyIds[dungeon.Pulls[i]] = FirstPullEnemyId + i;
        _noEnemy = () => _current is { Alive: 0 };
        _enemyInCombat = () => _current is { Alive: > 0 };
        _affixEnemyId = FirstPullEnemyId + dungeon.Pulls.Count;
        _affixes = new AffixRun(ctx, hero, dungeon, _enemyInCombat, () => _ctx.Boss, SpawnByAffix);
        ctx.EnemyDemising += Demising;
        _partyRules = incomingDamage && hero.Record.Role == Role.Healer;
        _memberDied = MemberDied;
        if (incomingDamage && pattern != null && hero.Record.Role is Role.Tank or Role.Healer && dungeon.Level is { } level)
            _pattern = new DamagePatternRun(ctx, pattern, level, PhaseActive, PhaseEnemy);
    }

    private bool PhaseActive(IncomingHitPhase phase) =>
        !_wiped && _inCombat && (phase == IncomingHitPhase.Any || phase == IncomingHitPhase.Boss == _bossFight);

    private EnemyTarget? PhaseEnemy(IncomingHitPhase phase)
    {
        var active = _ctx.ActiveEnemies;
        if (active.Count == 0) return null;
        return _bossFight ? active.FirstOrDefault(e => e.IsBoss) ?? active[0] : active[0];
    }

    public (SimTime End, double TargetSeconds, double BossSeconds, IReadOnlyList<PartyEnemy> Enemies) Run()
    {
        foreach (string key in _dungeon.Affixes) DungeonAffix.ByKey(key)?.Begin(_affixes);
        if (_partyRules) foreach (var member in _ctx.Party) member.Died += _memberDied;
        for (_run = 0; _run < _plans.Count; _run++)
        {
            var plan = _plans[_run];
            if (_run > 0 && plan.Root.ChainWith == null && plan.Root.DowntimeSeconds > 0)
            {
                _downtimeEnd = _ctx.CurrentTime + SimTime.FromSeconds(plan.Root.DowntimeSeconds);
                Refresh();
                _ctx.RunUntil(_downtimeEnd < _limit ? _downtimeEnd : _limit);
                if (_ctx.CurrentTime >= _limit) break;
                if (_partyRules)
                {
                    if (_wiped)
                    {
                        _revival?.Cancel();
                        Revival(_ctx);
                    }
                    else RestoreParty();
                }
            }
            _current = new RunState();
            Spawn(plan.Root);
            var first = _current.Pulls[0].Enemies;
            if (first.Count > 0) _ctx.Player.CurrentTarget = first.FirstOrDefault(e => !e.IsPriority) ?? first[0];
            Refresh();
            bool ended = Fight(_current);
            _current = null;
            if (!ended) break;
        }
        var end = _ctx.CurrentTime < _limit ? _ctx.CurrentTime : _limit;
        var enemies = new List<PartyEnemy>(_arrivals.Count);
        foreach (var (enemy, arrival) in _arrivals)
        {
            if (!arrival.Gone) _targetSeconds += (end - arrival.At).TotalSeconds;
            enemies.Add(new PartyEnemy(arrival.At, enemy.DiesAt, enemy.MaxHealth, enemy.HeroDamage, arrival.BossFight));
        }
        if (_bossSince != SimTime.Infinite) _bossSeconds += (end - _bossSince).TotalSeconds;
        _ctx.EnemyDemising -= Demising;
        if (_partyRules) foreach (var member in _ctx.Party) member.Died -= _memberDied;
        _affixes.RaiseEnded();
        return (end, _targetSeconds, _bossSeconds, enemies);
    }

    private bool Fight(RunState run)
    {
        while (true)
        {
            if (run.Alive > 0)
            {
                if (_ctx.Player.CurrentTarget is not { IsSleeping: false })
                {
                    var active = _ctx.ActiveEnemies;
                    _ctx.Player.CurrentTarget = active.FirstOrDefault(e => !e.IsPriority) ?? active[0];
                }
                if (!_act(_limit, _noEnemy)) return false;
            }
            if (run.Entering.Count == 0) return true;
            if (!_ctx.RunUntil(_limit, _enemyInCombat)) return false;
            _ctx.RunUntil(_ctx.CurrentTime);
        }
    }

    private void Spawn(DungeonPull pull)
    {
        var run = _current!;
        var state = new PullState(pull);
        run.Pulls.Add(state);
        var now = _ctx.CurrentTime;
        bool bossFight = pull.IsBoss || BossInCombat(run);
        int slot = 1;
        foreach (var group in pull.Groups.OrderBy(g => g.Priority))
        {
            var dies = now + SimTime.FromSeconds(pull.DiesSeconds(group) * _varianceScale);
            var entry = new Entry(state, group, slot, now + SimTime.FromSeconds(group.FirstSeenSeconds * _varianceScale), dies, bossFight);
            slot += group.Count;
            run.Count += group.Count;
            if (group.FirstSeenSeconds > 0)
            {
                run.Entering.Add(entry);
                _ctx.ScheduleAt(entry.At, _ => EnterLate(run, entry), "First seen");
            }
            else Enter(run, entry);
        }

        if (pull.Join is not { } join) return;
        if (join.Triggers == 0) JoinNow(state);
        else if (join.OffsetMs is { } ms) _ctx.Schedule(SimTime.FromMilliseconds((long)Math.Round(ms * _varianceScale)), _ => JoinNow(state), "Pull with");
        else if (join.OffsetPct is { } pct)
        {
            var at = now + SimTime.FromSeconds(pull.DurationSeconds * _varianceScale * pull.DurationShareAtHealth(pct));
            _ctx.ScheduleAt(at, _ => JoinNow(state), "Pull with");
        }
    }

    private void Enter(RunState run, Entry entry)
    {
        var (state, group) = (entry.Pull, entry.Group);
        for (int i = 0; i < group.Count; i++)
        {
            var enemy = _ctx.AddEnemy(_enemyIds[state.Pull], entry.Slot + i, group.Name, maxHealth: group.Health!.Value * _dungeon.HealthScale);
            enemy.Difficulty = _dungeon.Level;
            enemy.IsBoss = group.Boss;
            enemy.IsPriority = group.Priority;
            enemy.SpiritPointValue = group.Spirit;
            enemy.FollowTime(_ctx, entry.At, entry.Dies);
            _ctx.ScheduleAt(entry.Dies, c => c.RemoveEnemy(enemy, defeated: true, died: true), "Enemy dies");
            if (group.Cast is { } cast) enemy.CastOnCooldown(_ctx, cast);
            state.Enemies.Add(enemy);
            _arrivals[enemy] = new Arrival(entry.At, run, state, enemy.IsBoss && state.Pull.Final, entry.BossFight);
            run.Alive++;
            _affixes.RaiseEnemyEntered(enemy);
        }
    }

    private EnemyTarget? SpawnByAffix(string name, double hitPoints, double seconds, bool priority, double spirit)
    {
        var run = _current;
        if (run == null) return null;
        var state = run.Pulls.FirstOrDefault(p => p.Pull.Name == AffixPullName);
        if (state == null) run.Pulls.Add(state = new PullState(new DungeonPull(AffixPullName, [], seconds)));
        var now = _ctx.CurrentTime;
        var dies = now + SimTime.FromSeconds(seconds);
        var enemy = _ctx.AddEnemy(_affixEnemyId, _affixSlot++, name, maxHealth: hitPoints * _dungeon.HealthScale);
        enemy.Difficulty = _dungeon.Level;
        enemy.IsPriority = priority;
        enemy.SpiritPointValue = spirit;
        enemy.FollowTime(_ctx, now, dies);
        _ctx.ScheduleAt(dies, c => c.RemoveEnemy(enemy, defeated: true, died: true), "Enemy dies");
        state.Enemies.Add(enemy);
        _arrivals[enemy] = new Arrival(now, run, state, false, BossInCombat(run));
        run.Count++;
        run.Alive++;
        _affixes.RaiseEnemyEntered(enemy);
        Refresh();
        return enemy;
    }

    private const string AffixPullName = "(affix)";

    private void EnterLate(RunState run, Entry entry)
    {
        if (run != _current) return;
        run.Entering.Remove(entry);
        Enter(run, entry);
        Refresh();
    }

    private bool BossInCombat(RunState run)
    {
        foreach (var pull in run.Pulls)
        {
            foreach (var enemy in pull.Enemies)
            {
                if (enemy.IsBoss && !_arrivals[enemy].Gone) return true;
            }
        }
        return false;
    }

    private void JoinNow(PullState host)
    {
        if (host.Joined || _current == null || !_current.Pulls.Contains(host)) return;
        host.Joined = true;
        Spawn(_dungeon.Pull(host.Pull.Join!.Pull)!);
        Refresh();
    }

    private void Demising(SimulationContext ctx, EnemyTarget enemy)
    {
        if (!_arrivals.TryGetValue(enemy, out var arrival) || arrival.Gone) return;
        arrival.Gone = true;
        _targetSeconds += (ctx.CurrentTime - arrival.At).TotalSeconds;
        var run = arrival.Run;
        var pull = arrival.Pull;
        pull.Deaths++;
        run.Alive--;
        run.Deaths++;
        if (run != _current) return;
        foreach (var host in run.Pulls.ToList())
        {
            if (host.Joined || host.Pull.Join is not { } join) continue;
            bool due = run.Alive == 0 && run.Entering.Count == 0
                || join.AfterDeaths is { } deaths && host.Deaths >= deaths.Of(host.Pull.EnemyCount)
                || join.AfterDeathsTotal is { } total && run.Deaths >= total.Of(run.Count);
            if (due) JoinNow(host);
        }
        Refresh();
    }

    private void MemberDied(PartyMember member, SimulationContext ctx)
    {
        if (_wiped) return;
        foreach (var m in ctx.Party)
        {
            if (!m.Health.IsDead) return;
        }
        _wiped = true;
        _pattern?.Update();
        _revival = ctx.Schedule(SimTime.FromSeconds(PartyRevival.Seconds), Revival, "Party revives");
    }

    private void Revival(SimulationContext ctx)
    {
        _wiped = false;
        _revival = null;
        RestoreParty();
        _pattern?.Update();
    }

    private void RestoreParty()
    {
        foreach (var member in _ctx.Party)
        {
            if (member.Health.IsDead)
            {
                _ctx.Revive(member, 1.0);
                if (member.Actor is Hero hero)
                {
                    double spirit = hero.ResourceAmount(Hero.SpiritPoints);
                    if (spirit > 0) hero.SpendResource(Hero.SpiritPoints, spirit * (1 - PartyRevival.SpiritShare), _ctx);
                }
            }
            else member.Health.Restore(member.Health.Max - member.Health.Current, _ctx);
        }
    }

    private void Refresh()
    {
        bool trash = false, boss = false, final = false;
        if (_current != null)
        {
            foreach (var pull in _current.Pulls)
            {
                foreach (var enemy in pull.Enemies)
                {
                    if (_arrivals[enemy].Gone) continue;
                    if (enemy.IsBoss) boss = true;
                    else trash = true;
                    if (_arrivals[enemy].FinalBoss) final = true;
                }
            }
        }
        _ctx.Trash = trash;
        _ctx.Boss = boss;
        _ctx.FinalBoss = final;
        if (_inCombat != (trash || boss))
        {
            _inCombat = trash || boss;
            _affixes.RaiseCombatChanged();
        }
        if (_bossFight != boss)
        {
            _bossFight = boss;
            _affixes.RaiseBossChanged();
        }
        _pattern?.Update();
        var now = _ctx.CurrentTime;
        if (boss && _bossSince == SimTime.Infinite) _bossSince = now;
        if (!boss && _bossSince != SimTime.Infinite)
        {
            _bossSeconds += (now - _bossSince).TotalSeconds;
            _bossSince = SimTime.Infinite;
        }
        if (_bossAuras != boss)
        {
            _bossAuras = boss;
            foreach (var aura in _hero.BossAuras)
            {
                if (boss) _hero.Auras.Apply(aura, now);
                else _hero.Auras.Remove(aura, now);
            }
        }
        Estimate();
    }

    private void Estimate()
    {
        var now = _ctx.CurrentTime;
        double at;
        if (_current != null)
        {
            double left = 0;
            foreach (var pull in _current.Pulls)
            {
                foreach (var enemy in pull.Enemies)
                {
                    if (!_arrivals[enemy].Gone) left = Math.Max(left, (enemy.DiesAt - now).TotalSeconds);
                }
            }
            foreach (var entry in _current.Entering) left = Math.Max(left, (entry.Dies - now).TotalSeconds);
            var plan = _plans[_run];
            foreach (var member in plan.Members)
            {
                if (_current.Pulls.Any(p => p.Pull == member)) continue;
                left = Math.Max(left, plan.SecondsOf(member));
            }
            at = now.TotalSeconds + left;
        }
        else at = _downtimeEnd.TotalSeconds;

        SimTime nextTrash = SimTime.Infinite, nextBoss = SimTime.Infinite;
        int first = _current != null ? _run + 1 : _run;
        for (int i = first; i < _plans.Count; i++)
        {
            var plan = _plans[i];
            if ((_current != null || i > first) && plan.Root.ChainWith == null) at += plan.Root.DowntimeSeconds;
            var start = SimTime.FromSeconds(at);
            if (plan.HasTrash && nextTrash == SimTime.Infinite) nextTrash = start;
            if (plan.HasBoss && nextBoss == SimTime.Infinite) nextBoss = start;
            at += plan.Seconds;
        }
        _ctx.NextTrashAt = nextTrash;
        _ctx.NextBossAt = nextBoss;
        _ctx.FightEnd = at >= _limit.TotalSeconds ? _limit : SimTime.FromSeconds(at);
    }

    private sealed class RunPlan
    {
        public readonly DungeonPull Root;
        public readonly IReadOnlyList<DungeonPull> Members;
        public readonly double Seconds;
        public readonly bool HasTrash, HasBoss;
        private readonly double _varianceScale;

        public RunPlan(DungeonPull root, IReadOnlyList<DungeonPull> members, double varianceScale)
        {
            Root = root;
            Members = members;
            _varianceScale = varianceScale;
            Seconds = members.Max(SecondsOf);
            HasTrash = members.Any(m => m.Groups.Any(g => !g.Boss));
            HasBoss = members.Any(m => m.IsBoss);
        }

        public double SecondsOf(DungeonPull pull) => pull.EndSeconds * _varianceScale;
    }

    private sealed class RunState
    {
        public readonly List<PullState> Pulls = [];
        public readonly List<Entry> Entering = [];
        public int Alive, Deaths, Count;
    }

    private sealed class PullState(DungeonPull pull)
    {
        public readonly DungeonPull Pull = pull;
        public readonly List<EnemyTarget> Enemies = [];
        public int Deaths;
        public bool Joined;
    }

    private sealed class Entry(PullState pull, EnemyGroup group, int slot, SimTime at, SimTime dies, bool bossFight)
    {
        public readonly PullState Pull = pull;
        public readonly EnemyGroup Group = group;
        public readonly int Slot = slot;
        public readonly SimTime At = at;
        public readonly SimTime Dies = dies;
        public readonly bool BossFight = bossFight;
    }

    private sealed class Arrival(SimTime at, RunState run, PullState pull, bool finalBoss, bool bossFight)
    {
        public readonly SimTime At = at;
        public readonly RunState Run = run;
        public readonly PullState Pull = pull;
        public readonly bool FinalBoss = finalBoss;
        public readonly bool BossFight = bossFight;
        public bool Gone;
    }
}
