namespace FellowshipSim.Core.Engine;

internal sealed class FightRecorder : IFightRecorder
{
    public const int BandFights = 1000;
    public const double RollingSeconds = SimTimeline.WindowSeconds;
    public const int SpanFights = 100;

    private Tally? _tally;
    private int _fight;
    private double[] _damage = [];
    private TallyName? _lastName;
    private SourceTally? _lastSource;
    private readonly Dictionary<Aura, AuraState> _active = new(ReferenceEqualityComparer.Instance);
    private int _generation;
    private Dictionary<AuraSpanKey, List<double>>? _spans;
    private List<CastReport>? _casts;
    private readonly Dictionary<Ability, double> _castStarts = new(ReferenceEqualityComparer.Instance);
    private List<HitReport>? _hits;
    private readonly Hero _hero;
    private double[] _spirit = [];
    private int _spiritFilled;
    private double _lastSpirit;
    private double _spiritMax;
    private readonly HealthRecorder _health;

    public FightRecorder(Hero hero)
    {
        _hero = hero;
        _health = new HealthRecorder(hero);
        hero.OnResourceGained += (resource, _, _, ctx) =>
        {
            if (resource == Hero.SpiritPoints) SpiritChanged(ctx.CurrentTime);
        };
        hero.OnResourceSpent += (resource, _, now) =>
        {
            if (resource == Hero.SpiritPoints) SpiritChanged(now);
        };
        hero.OnDamageDealt += OnHit;
        hero.OnCastStarted += (ability, _, now) =>
        {
            if (_casts != null) _castStarts[ability] = now.TotalSeconds;
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (_tally == null) return;
            _tally.Source(ability.TallyName).Casts++;
            if (_casts != null)
            {
                var start = _castStarts.Remove(ability, out var started) ? started : now.TotalSeconds;
                var at = _casts.Count;
                while (at > 0 && _casts[at - 1].Time > start) at--;
                _casts.Insert(at, new CastReport(start, ability.Name, ability.Id));
            }
            if (_hero.ResourceAmount(Hero.SpiritPoints) != _lastSpirit) SpiritChanged(now);
        };
        hero.SpiritOfHeroismStarted += ctx =>
        {
            if (_hero.ResourceAmount(Hero.SpiritPoints) != _lastSpirit) SpiritChanged(ctx.CurrentTime);
        };
        Watch(hero.Auras, onTarget: false);
    }

    public bool KeepFight { get; set; }

    public RolledFight Fight => new(_casts?.ToList() ?? [], _hits?.ToList() ?? [], _health.HitsTaken, _health.Heals, _health.Deaths);

    public Tally Into { get; set; } = new();

    public void Begin(int fight, int seconds)
    {
        var tally = Into;
        _tally = tally;
        _fight = fight;
        _lastName = null;
        if (_damage.Length == seconds) Array.Clear(_damage);
        else _damage = new double[seconds];
        _active.Clear();
        _generation++;
        _spans = fight < SpanFights ? new() : null;
        _castStarts.Clear();
        _casts = fight < SpanFights || KeepFight ? new() : null;
        _hits = KeepFight ? new() : null;
        if (_spirit.Length == seconds) Array.Clear(_spirit);
        else _spirit = new double[seconds];
        _spiritFilled = 0;
        _lastSpirit = _hero.ResourceAmount(Hero.SpiritPoints);
        _spiritMax = _hero.Resources.Get(Hero.SpiritPoints).Max;
        _health.Begin(seconds, tally.Health, sampled: _spans != null, keep: KeepFight);
    }

    private void SpiritChanged(SimTime now)
    {
        if (_tally == null) return;
        FillSpirit(Math.Min(_spirit.Length, (int)Math.Ceiling(now.TotalSeconds)));
        _lastSpirit = _hero.ResourceAmount(Hero.SpiritPoints);
    }

    private void FillSpirit(int upTo)
    {
        for (; _spiritFilled < upTo; _spiritFilled++) _spirit[_spiritFilled] = _lastSpirit;
    }

    public void WatchTargets(SimulationContext ctx)
    {
        _ctx = ctx;
        _health.Watch(ctx);
        _primary = ctx.AllEnemies.FirstOrDefault();
        foreach (var enemy in ctx.AllEnemies) Watch(enemy.Auras, onTarget: true);
        ctx.EnemySpawned += enemy => Watch(enemy.Auras, onTarget: true);
    }

    private EnemyTarget? _primary;

    private SimulationContext? _ctx;

    public void End(SimTime duration, double targetSeconds, double bossSeconds, IReadOnlyList<PartyEnemy>? party)
    {
        var tally = _tally!;
        tally.TargetSeconds += targetSeconds;
        tally.BossSeconds += bossSeconds;
        if (party != null) tally.AddParty(party, duration);
        foreach (var state in _active.Values) Close(state, Earlier(state.Aura.ExpiresAt, duration));
        _active.Clear();
        var health = _health.End(duration);
        var seconds = Math.Min(_spirit.Length, (int)Math.Ceiling(duration.TotalSeconds));
        tally.LongestSeconds = Math.Max(tally.LongestSeconds, seconds);
        FillSpirit(seconds);
        tally.AddSpirit(_spirit, seconds, _spiritMax);
        tally.AddFight(_fight, _damage, seconds, _spans, _casts, _spans != null ? _spirit[..seconds] : null, health);
        _tally = null;
    }

    private void OnHit(in DamageContext hit)
    {
        if (_tally == null) return;
        var second = Math.Clamp((int)hit.Timestamp.TotalSeconds, 0, _damage.Length - 1);
        _damage[second] += hit.Amount;
        if (ReferenceEquals(hit.Target, _primary)) _tally.PrimaryDamage += hit.Amount;
        if (hit.Target is { IsBoss: true }) _tally.BossDamage += hit.Amount;
        if (_ctx is { Boss: true }) _tally.BossFightDamage += hit.Amount;
        if (!ReferenceEquals(hit.AbilityTallyName, _lastName))
        {
            _lastName = hit.AbilityTallyName;
            _lastSource = _tally.Source(hit.AbilityTallyName);
        }
        _hits?.Add(new HitReport(hit.Timestamp.TotalSeconds, hit.AbilityName, hit.AbilityId, hit.Amount, hit.IsCrit));
        var source = _lastSource!;
        if (source.Id == 0) source.Id = hit.AbilityId;
        if (source.Group == null && hit.AbilityGroup is { } group && group != hit.AbilityTallyName) source.Group = group;
        source.Damage += hit.Amount;
        source.Hits++;
        source.Crits += hit.CritChance >= 0 ? hit.CritChance : hit.IsCrit ? 1.0 : 0.0;
    }

    private void Watch(AuraContainer auras, bool onTarget)
    {
        var watch = new AuraWatch(onTarget);
        auras.OnGained += (aura, _, now) => Gained(watch, aura, now);
        auras.OnStacksLost += (aura, _, now) =>
        {
            if (_tally != null && Active(watch, aura) is { } state) Restack(state, aura, now);
        };
        auras.OnRemoved += (aura, now) =>
        {
            if (_tally == null || Active(watch, aura) is not { } state) return;
            _active.Remove(state.Aura);
            var end = Earlier(aura.ExpiresAt, now);
            Close(state, end);
            state.Key.Active = null;
            state.Key.LastEnd = end;
            state.Key.HasEnded = true;
        };
    }

    private AuraState? Active(AuraWatch watch, Aura aura)
    {
        if (!KeysOf(watch).TryGetValue(aura.Id, out var key) || key.Active is not { } state) return null;
        if (!ReferenceEquals(state.Aura, aura))
        {
            _active.Remove(state.Aura);
            state.Aura = aura;
            _active[aura] = state;
        }
        return state;
    }

    private void Gained(AuraWatch watch, Aura aura, SimTime now)
    {
        if (_tally == null) return;
        if (Active(watch, aura) is { } state)
        {
            state.Tally.Refreshes++;
            state.Tally.MaxStacks = Math.Max(state.Tally.MaxStacks, aura.Stacks);
            Restack(state, aura, now);
            return;
        }
        if (!KeysOf(watch).TryGetValue(aura.Id, out var key)) watch.Keys[aura.Id] = key = new AuraKeyState();
        AuraTally tally;
        if (ReferenceEquals(key.TallyOf, _tally) && ReferenceEquals(key.TallyName, aura.Def.TallyName)) tally = key.Tally!;
        else
        {
            tally = _tally.Aura(new AuraSpanKey(aura.Def.TallyName, watch.OnTarget));
            (key.Tally, key.TallyOf, key.TallyName) = (tally, _tally, aura.Def.TallyName);
        }
        if (tally.LogId == 0) tally.LogId = aura.LogId;
        tally.MaxStacks = Math.Max(tally.MaxStacks, aura.Stacks);
        tally.StackCap = Math.Max(tally.StackCap, aura.MaxStacks);
        tally.Applications++;
        if (key.HasEnded)
        {
            tally.Gaps++;
            tally.GapSeconds += (now - key.LastEnd).TotalSeconds;
        }
        var applied = key.State ??= new AuraState(key, watch.OnTarget);
        (applied.Aura, applied.Tally, applied.Start, applied.Changed, applied.Stacks) = (aura, tally, now, now, aura.Stacks);
        key.Active = applied;
        _active[aura] = applied;
    }

    private static void Restack(AuraState state, Aura aura, SimTime now)
    {
        Advance(state, now);
        state.Stacks = aura.Stacks;
    }

    private void Close(AuraState state, SimTime end)
    {
        Advance(state, end);
        state.Tally.UpSeconds += (end - state.Start).TotalSeconds;
        if (_spans == null) return;
        var key = new AuraSpanKey(state.Aura.Def.TallyName, state.OnTarget);
        if (!_spans.TryGetValue(key, out var spans)) _spans[key] = spans = [];
        spans.Add(state.Start.TotalSeconds);
        spans.Add(end.TotalSeconds);
    }

    private static void Advance(AuraState state, SimTime now)
    {
        var seconds = (now - state.Changed).TotalSeconds;
        state.Tally.StackSeconds += state.Stacks * seconds;
        if (state.Aura.MaxStacks > 1 && state.Stacks >= state.Aura.MaxStacks) state.Tally.AtMaxSeconds += seconds;
        state.Changed = now;
    }

    private static SimTime Earlier(SimTime first, SimTime second) => first < second ? first : second;

    private Dictionary<AuraId, AuraKeyState> KeysOf(AuraWatch watch)
    {
        if (watch.Generation != _generation)
        {
            watch.Keys.Clear();
            watch.Generation = _generation;
        }
        return watch.Keys;
    }

    private sealed class AuraWatch(bool onTarget)
    {
        public bool OnTarget { get; } = onTarget;
        public int Generation = -1;
        public readonly Dictionary<AuraId, AuraKeyState> Keys = new();
    }

    private sealed class AuraKeyState
    {
        public AuraState? Active;
        public AuraState? State;
        public bool HasEnded;
        public SimTime LastEnd;
        public AuraTally? Tally;
        public Tally? TallyOf;
        public TallyName? TallyName;
    }

    internal readonly record struct AuraSpanKey(TallyName Aura, bool OnTarget);

    internal sealed record Sample(int Fight, double Damage, Dictionary<AuraSpanKey, List<double>> Spans, List<CastReport> Casts, double[] Spirit,
        double[]? Health);

    private sealed class AuraState(AuraKeyState key, bool onTarget)
    {
        public AuraKeyState Key { get; } = key;
        public bool OnTarget { get; } = onTarget;
        public Aura Aura = null!;
        public AuraTally Tally = null!;
        public SimTime Start;
        public SimTime Changed;
        public int Stacks;
    }

    internal sealed class SourceTally
    {
        public double Damage, Crits;
        public long Casts, Hits;
        public int Id;
        public TallyName? Group;

        public void Add(SourceTally other)
        {
            if (Id == 0) Id = other.Id;
            Group ??= other.Group;
            Damage += other.Damage;
            Casts += other.Casts;
            Hits += other.Hits;
            Crits += other.Crits;
        }
    }

    internal sealed class AuraTally
    {
        public double UpSeconds, StackSeconds, AtMaxSeconds, GapSeconds;
        public long Applications, Refreshes, Gaps;
        public int MaxStacks, StackCap, LogId;

        public void Add(AuraTally other)
        {
            if (LogId == 0) LogId = other.LogId;
            UpSeconds += other.UpSeconds;
            StackSeconds += other.StackSeconds;
            AtMaxSeconds += other.AtMaxSeconds;
            GapSeconds += other.GapSeconds;
            Applications += other.Applications;
            Refreshes += other.Refreshes;
            Gaps += other.Gaps;
            MaxStacks = Math.Max(MaxStacks, other.MaxStacks);
            StackCap = Math.Max(StackCap, other.StackCap);
        }
    }

    internal sealed class Tally
    {
        public const double BandLowPercentile = 0.05;

        public const double BandHighPercentile = 0.95;

        public const double FullUptime = 0.999;

        private const int ValuesPerSpan = 2;

        private readonly record struct AuraSpan(double Start, double End);

        public int Fights;
        public double[] DamageSum = [];
        public readonly List<MonteCarloChunk.BandFight> Band = [];
        public readonly List<Sample> Samples = [];
        public HealthTally Health = new();
        public double[] SpiritSum = [];
        public int[] SpiritFights = [];
        public double SpiritMax;

        public void AddSpirit(double[] spirit, int seconds, double max)
        {
            Grow(spirit.Length);
            for (var i = 0; i < seconds; i++)
            {
                SpiritSum[i] += spirit[i];
                SpiritFights[i]++;
            }
            SpiritMax = Math.Max(SpiritMax, max);
        }

        private void Grow(int seconds)
        {
            if (SpiritSum.Length >= seconds) return;
            Array.Resize(ref SpiritSum, seconds);
            Array.Resize(ref SpiritFights, seconds);
        }

        public SpiritTimeline Spirit()
        {
            var seconds = SpiritFights.Count(n => n > 0);
            var mean = Enumerable.Range(0, seconds).Select(i => SpiritSum[i] / SpiritFights[i]).ToList();
            return new SpiritTimeline(mean, Typical()?.Spirit ?? [], SpiritMax);
        }
        public readonly Dictionary<TallyName, SourceTally> Sources = new();
        public readonly Dictionary<AuraSpanKey, AuraTally> Auras = new();
        public double PrimaryDamage;
        public double BossDamage, BossFightDamage, BossSeconds;
        public double TargetSeconds;
        public int LongestSeconds;
        public double[] PartyDamageSum = [];
        public double PartyDamage, HeroPartyDamage;
        public double PartyBossFightDamage, HeroPartyBossFightDamage;

        public void AddParty(IReadOnlyList<PartyEnemy> enemies, SimTime end)
        {
            var seconds = (int)Math.Ceiling(end.TotalSeconds);
            if (PartyDamageSum.Length < seconds) Array.Resize(ref PartyDamageSum, seconds);
            foreach (var enemy in enemies)
            {
                var lost = enemy.HealthLost(end);
                var hero = Math.Min(enemy.HeroDamage, lost);
                PartyDamage += lost;
                HeroPartyDamage += hero;
                if (enemy.BossFight)
                {
                    PartyBossFightDamage += lost;
                    HeroPartyBossFightDamage += hero;
                }
                var first = Math.Max(0, (int)enemy.Start.TotalSeconds);
                for (var s = first; s < seconds; s++)
                {
                    var from = SimTime.FromSeconds(s);
                    var to = SimTime.FromSeconds(s + 1) < end ? SimTime.FromSeconds(s + 1) : end;
                    if (from >= enemy.DiesAt) break;
                    PartyDamageSum[s] += enemy.HealthLost(to) - enemy.HealthLost(from);
                }
            }
        }

        public SourceTally Source(TallyName name)
        {
            if (!Sources.TryGetValue(name, out var source)) Sources[name] = source = new SourceTally();
            return source;
        }

        public AuraTally Aura(AuraSpanKey key)
        {
            if (!Auras.TryGetValue(key, out var aura)) Auras[key] = aura = new AuraTally();
            return aura;
        }

        public void AddFight(int fight, double[] damage, int seconds, Dictionary<AuraSpanKey, List<double>>? spans,
            List<CastReport>? casts, double[]? spirit, double[]? health)
        {
            Fights++;
            if (spans != null) Samples.Add(new Sample(fight, damage.Sum(), spans, casts ?? [], spirit ?? [], health));
            if (DamageSum.Length < damage.Length) Array.Resize(ref DamageSum, damage.Length);
            for (var i = 0; i < damage.Length; i++) DamageSum[i] += damage[i];
            if (fight < BandFights) Band.Add(new MonteCarloChunk.BandFight(fight, Array.ConvertAll(damage[..Math.Min(seconds, damage.Length)], d => (float)d)));
        }

        public void Merge(Tally other)
        {
            if (other.Fights == 0) return;
            Fights += other.Fights;
            PrimaryDamage += other.PrimaryDamage;
            BossDamage += other.BossDamage;
            BossFightDamage += other.BossFightDamage;
            BossSeconds += other.BossSeconds;
            TargetSeconds += other.TargetSeconds;
            LongestSeconds = Math.Max(LongestSeconds, other.LongestSeconds);
            PartyDamage += other.PartyDamage;
            HeroPartyDamage += other.HeroPartyDamage;
            PartyBossFightDamage += other.PartyBossFightDamage;
            HeroPartyBossFightDamage += other.HeroPartyBossFightDamage;
            if (PartyDamageSum.Length < other.PartyDamageSum.Length) Array.Resize(ref PartyDamageSum, other.PartyDamageSum.Length);
            for (var i = 0; i < other.PartyDamageSum.Length; i++) PartyDamageSum[i] += other.PartyDamageSum[i];
            if (DamageSum.Length < other.DamageSum.Length) Array.Resize(ref DamageSum, other.DamageSum.Length);
            for (var i = 0; i < other.DamageSum.Length; i++) DamageSum[i] += other.DamageSum[i];
            Band.AddRange(other.Band);
            Samples.AddRange(other.Samples);
            Grow(other.SpiritSum.Length);
            for (var i = 0; i < other.SpiritSum.Length; i++)
            {
                SpiritSum[i] += other.SpiritSum[i];
                SpiritFights[i] += other.SpiritFights[i];
            }
            SpiritMax = Math.Max(SpiritMax, other.SpiritMax);
            foreach (var (name, source) in other.Sources) Source(name).Add(source);
            foreach (var (key, aura) in other.Auras) Aura(key).Add(aura);
            Health.Merge(other.Health);
        }

        public MonteCarloChunk.ReportTotals ToTotals() => new()
        {
            Fights = Fights,
            DamageSum = UpToLongest(DamageSum),
            Band = [.. Band],
            Samples = Samples.Select(s => new MonteCarloChunk.SampleFight(s.Fight, s.Damage,
                s.Spans.Select(a => new MonteCarloChunk.AuraSpans(a.Key.Aura.Name, a.Key.OnTarget, a.Value)).ToList(), s.Casts, s.Spirit, s.Health)).ToList(),
            SpiritSum = UpToLongest(SpiritSum),
            SpiritFights = UpToLongest(SpiritFights),
            SpiritMax = SpiritMax,
            Sources = Sources.Select(s => new MonteCarloChunk.SourceTotals(s.Key.Name, s.Value.Damage, s.Value.Crits, s.Value.Casts, s.Value.Hits, s.Value.Id, s.Value.Group?.Name)).ToList(),
            Auras = Auras.Select(a => new MonteCarloChunk.AuraTotals(a.Key.Aura.Name, a.Key.OnTarget, a.Value.UpSeconds, a.Value.StackSeconds,
                a.Value.AtMaxSeconds, a.Value.GapSeconds, a.Value.Applications, a.Value.Refreshes, a.Value.Gaps, a.Value.MaxStacks,
                a.Value.StackCap, a.Value.LogId)).ToList(),
            PrimaryDamage = PrimaryDamage,
            BossDamage = BossDamage,
            BossFightDamage = BossFightDamage,
            BossSeconds = BossSeconds,
            TargetSeconds = TargetSeconds,
            LongestSeconds = LongestSeconds,
            PartyDamageSum = UpToLongest(PartyDamageSum),
            PartyDamage = PartyDamage,
            HeroPartyDamage = HeroPartyDamage,
            PartyBossFightDamage = PartyBossFightDamage,
            HeroPartyBossFightDamage = HeroPartyBossFightDamage,
            Health = Health.ToTotals(),
        };

        private T[] UpToLongest<T>(T[] perSecond) =>
            LongestSeconds > 0 && LongestSeconds < perSecond.Length ? perSecond[..LongestSeconds] : perSecond;

        public static Tally From(MonteCarloChunk.ReportTotals totals)
        {
            var tally = new Tally
            {
                Fights = totals.Fights,
                DamageSum = totals.DamageSum,
                SpiritSum = totals.SpiritSum,
                SpiritFights = totals.SpiritFights,
                SpiritMax = totals.SpiritMax,
                PrimaryDamage = totals.PrimaryDamage,
                BossDamage = totals.BossDamage,
                BossFightDamage = totals.BossFightDamage,
                BossSeconds = totals.BossSeconds,
                TargetSeconds = totals.TargetSeconds,
                LongestSeconds = totals.LongestSeconds,
                PartyDamageSum = totals.PartyDamageSum,
                PartyDamage = totals.PartyDamage,
                HeroPartyDamage = totals.HeroPartyDamage,
                PartyBossFightDamage = totals.PartyBossFightDamage,
                HeroPartyBossFightDamage = totals.HeroPartyBossFightDamage,
                Health = HealthTally.From(totals.Health),
            };
            tally.Band.AddRange(totals.Band);
            tally.Samples.AddRange(totals.Samples.Select(s => new Sample(s.Fight, s.Damage,
                s.Spans.ToDictionary(a => new AuraSpanKey(TallyName.Of(a.Name), a.OnTarget), a => a.Spans), s.Casts, s.Spirit, s.Health)));
            foreach (var source in totals.Sources)
            {
                tally.Sources[TallyName.Of(source.Name)] = new SourceTally
                {
                    Damage = source.Damage, Crits = source.Crits, Casts = source.Casts, Hits = source.Hits, Id = source.Id,
                    Group = source.Group is { } group ? TallyName.Of(group) : null,
                };
            }
            foreach (var aura in totals.Auras)
            {
                tally.Auras[new AuraSpanKey(TallyName.Of(aura.Name), aura.OnTarget)] = new AuraTally
                {
                    UpSeconds = aura.UpSeconds, StackSeconds = aura.StackSeconds, AtMaxSeconds = aura.AtMaxSeconds, GapSeconds = aura.GapSeconds,
                    Applications = aura.Applications, Refreshes = aura.Refreshes, Gaps = aura.Gaps, MaxStacks = aura.MaxStacks,
                    StackCap = aura.StackCap, LogId = aura.LogId,
                };
            }
            return tally;
        }

        public SimTimeline Timeline()
        {
            var seconds = LongestSeconds > 0 ? Math.Min(LongestSeconds, DamageSum.Length) : DamageSum.Length;
            var mean = DamageSum.Take(seconds).Select(d => Fights == 0 ? 0 : d / Fights).ToArray();
            var cumulative = Cumulative(mean);
            var rolling = Rolling(mean);
            var bandCumulative = Band.Select(b => Cumulative(Seconds(b.Damage, seconds))).ToList();
            var bandRolling = Band.Select(b => Rolling(Seconds(b.Damage, seconds))).ToList();
            var partyDps = PartyDamageSum.Length == 0 ? null
                : Rolling(Enumerable.Range(0, seconds).Select(i => i < PartyDamageSum.Length && Fights > 0 ? PartyDamageSum[i] / Fights : 0).ToArray());
            return new SimTimeline(cumulative, Percentile(bandCumulative, seconds, BandLowPercentile), Percentile(bandCumulative, seconds, BandHighPercentile),
                rolling, Percentile(bandRolling, seconds, BandLowPercentile), Percentile(bandRolling, seconds, BandHighPercentile), RollingSeconds, partyDps);
        }

        public List<AbilityReport> Abilities(double seconds)
        {
            var groups = Sources.Where(s => s.Value.Damage > 0 && s.Value.Group != null).Select(s => s.Value.Group!).ToHashSet();
            return Sources
                .Where(s => s.Value.Damage > 0 || groups.Contains(s.Key))
                .OrderByDescending(s => s.Value.Damage)
                .Select(s =>
                {
                    var source = s.Value;
                    double fights = Math.Max(1, Fights);
                    return new AbilityReport(s.Key.Name, source.Damage / fights, source.Damage / fights / seconds, source.Casts / fights, source.Hits / fights,
                        source.Hits > 0 ? source.Crits / source.Hits : 0, source.Hits > 0 ? source.Damage / source.Hits : 0, source.Id, source.Group?.Name);
                })
                .ToList();
        }

        public List<BuffReport> Buffs(double seconds)
        {
            var typical = Typical()?.Spans;
            return Auras
            .Where(a => a.Value.LogId != 0)
            .Select(a =>
            {
                var (aura, onTarget) = a.Key;
                var tally = a.Value;
                double fights = Math.Max(1, Fights);
                var span = onTarget && TargetSeconds > 0 ? TargetSeconds : fights * seconds;
                return new BuffReport(aura.Name, onTarget, tally.UpSeconds / span, tally.Applications / fights, tally.Refreshes / fights,
                    tally.Applications > 0 ? tally.UpSeconds / tally.Applications : 0, tally.UpSeconds > 0 ? tally.StackSeconds / tally.UpSeconds : 0,
                    tally.MaxStacks, tally.StackCap > 1 ? tally.AtMaxSeconds / span : 0, tally.Gaps > 0 ? tally.GapSeconds / tally.Gaps : 0, tally.LogId,
                    typical != null && typical.TryGetValue(a.Key, out var spans) ? Union(spans) : []);
            })
            .Where(b => !(b.Uptime >= FullUptime && b.Applications <= 1.0 && b.Refreshes == 0))
            .OrderBy(b => b.OnTarget)
            .ThenByDescending(b => b.Uptime)
            .ToList();
        }

        public HealthTimeline? HealthTimeline()
        {
            if (Health.HealthChangedFights == 0 || Samples.Count == 0) return null;
            var seconds = Samples.Max(s => s.Spirit.Length);
            var mean = new double[seconds];
            var percentile = new double[seconds];
            var values = new List<double>(Samples.Count);
            for (var i = 0; i < seconds; i++)
            {
                values.Clear();
                foreach (var sample in Samples)
                {
                    if (i < sample.Spirit.Length) values.Add(sample.Health?[i] ?? 1.0);
                }
                values.Sort();
                var sum = 0.0;
                foreach (var value in values) sum += value;
                mean[i] = sum / values.Count;
                percentile[i] = values[(int)Math.Round(HealthPercentile * (values.Count - 1))];
            }
            return new HealthTimeline(mean, percentile);
        }

        public const double HealthPercentile = 0.1;

        public int? TypicalFight() => Typical()?.Fight;

        public List<CastReport> Casts() => Typical()?.Casts ?? [];

        private Sample? Typical()
        {
            if (Samples.Count == 0) return null;
            var mean = Fights == 0 ? 0 : DamageSum.Sum() / Fights;
            return Samples.OrderBy(s => Math.Abs(s.Damage - mean)).ThenBy(s => s.Fight).First();
        }

        private static List<double> Union(List<double> spans)
        {
            var ordered = Enumerable.Range(0, spans.Count / ValuesPerSpan).Select(i => new AuraSpan(spans[ValuesPerSpan * i], spans[ValuesPerSpan * i + 1])).OrderBy(s => s.Start);
            var merged = new List<double>();
            foreach (var (start, end) in ordered)
            {
                if (merged.Count > 0 && start <= merged[^1]) merged[^1] = Math.Max(merged[^1], end);
                else
                {
                    merged.Add(start);
                    merged.Add(end);
                }
            }
            return merged;
        }

        private static double[] Seconds(float[] damage, int seconds)
        {
            var result = new double[seconds];
            for (var i = 0; i < Math.Min(seconds, damage.Length); i++) result[i] = damage[i];
            return result;
        }

        private static double[] Cumulative(double[] perSecond)
        {
            var sum = new double[perSecond.Length];
            var total = 0.0;
            for (var i = 0; i < perSecond.Length; i++) sum[i] = total += perSecond[i];
            return sum;
        }

        private static double[] Rolling(double[] perSecond)
        {
            var window = (int)RollingSeconds;
            var dps = new double[perSecond.Length];
            var sum = 0.0;
            for (var i = 0; i < perSecond.Length; i++)
            {
                sum += perSecond[i];
                if (i >= window) sum -= perSecond[i - window];
                dps[i] = sum / Math.Min(i + 1, window);
            }
            return dps;
        }

        private static double[] Percentile(List<double[]> fights, int seconds, double percentile)
        {
            var result = new double[seconds];
            if (fights.Count == 0) return result;
            var values = new double[fights.Count];
            var rank = (int)Math.Round(percentile * (fights.Count - 1));
            for (var s = 0; s < seconds; s++)
            {
                for (var f = 0; f < fights.Count; f++) values[f] = fights[f][s];
                Array.Sort(values);
                result[s] = values[rank];
            }
            return result;
        }
    }
}
