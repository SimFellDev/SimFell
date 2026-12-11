using System.Collections.Concurrent;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Engine;

public class MonteCarloResult
{
    public double MeanDps { get; init; }
    public double MinDps { get; init; }
    public double MaxDps { get; init; }
    public double StandardDeviation { get; init; }
    public double TotalMeanDamage { get; init; }
    public Dictionary<string, double> AbilityDpsBreakdown { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<double> IterationDamage { get; init; } = [];
    public DpsDistribution? Distribution { get; init; }
    public int Iterations { get; init; }
    public double? TargetError { get; init; }
    public double DurationSeconds { get; init; }
    public SimTimeline? Timeline { get; init; }
    public IReadOnlyList<AbilityReport> Abilities { get; init; } = [];
    public IReadOnlyList<BuffReport> Buffs { get; init; } = [];
    public IReadOnlyList<CastReport> Casts { get; init; } = [];
    public int? TypicalFight { get; init; }
    public IReadOnlyList<HitReport> Hits { get; init; } = [];
    public SpiritTimeline? Spirit { get; init; }
    public double PrimaryTargetDps { get; init; }
    public double BossDps { get; init; }
    public double BossFightDps { get; init; }
    public double? PartyDps { get; init; }
    public double? GroupDamageShare { get; init; }
    public double? GroupDamageShareBossFights { get; init; }
    public double? GroupDamageShareTrash { get; init; }

    public double? MeanDtps { get; init; }
    public double? MeanUnmitigatedDtps { get; init; }
    public double? MeanHps { get; init; }
    public double? MeanRawHps { get; init; }
    public double? OverhealShare { get; init; }
    public IReadOnlyList<DamageTakenReport>? DamageTaken { get; init; }
    public IReadOnlyList<HealingReport>? Healing { get; init; }
    public DeathsReport? Deaths { get; init; }
    public PartyDeathsReport? PartyDeaths { get; init; }
    public PartyDamageTakenReport? PartyDamageTaken { get; init; }
    public double? MeanPartyDtps { get; init; }
    public HealthTimeline? HealthTimeline { get; init; }
    public IReadOnlyList<HitTakenReport>? HitsTaken { get; init; }
    public IReadOnlyList<HealReport>? Heals { get; init; }
    public IReadOnlyList<DeathReport>? DeathEvents { get; init; }

    public double? MeanExternalHealingRequired { get; init; }
    public double? MeanExternalHealingRequiredShare { get; init; }
    public double? ExternalHealingRequiredStandardDeviation { get; init; }
    public double? ExternalHealingRequiredShareStandardDeviation { get; init; }
    public IReadOnlyList<double>? ExternalHealingTimeline { get; init; }
    public double? ExternalHealingInterval { get; init; }

    public HeroSeries? HeroSeries { get; init; }

    public DpsDistribution? HpsDistribution { get; init; }
}

public class MonteCarloSimulator
{
    private readonly Func<Hero> _newHero;
    private readonly AplActionLists _actions;
    private readonly ConcurrentBag<Worker> _idle = [];

    public MonteCarloSimulator(Func<Hero> newHero, AplActionLists actions)
    {
        _newHero = newHero;
        _actions = actions;
        _idle.Add(NewWorker());
    }

    public MonteCarloSimulator(CharacterBuild build, AplActionLists actions) : this(() => HeroImporter.Import(build), actions) { }

    public static int DefaultDegreeOfParallelism => Math.Max(1, Environment.ProcessorCount * 4 / 5);

    public MonteCarloResult Run(SimTime duration, int iterations = 100, int targetCount = 1, int firstSeed = 1,
        int? degreeOfParallelism = null, bool keepFightDamage = false, Action<int>? progress = null,
        CancellationToken cancellationToken = default, FightOptions? fight = null, bool rollTypicalFight = false,
        double targetError = 0, Action<TargetErrorMoments>? merged = null)
    {
        fight ??= FightOptions.Default;
        double[]? fightDamage = keepFightDamage ? new double[iterations] : null;
        var fightDps = new double[iterations];
        var total = new Totals();
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = degreeOfParallelism ?? DefaultDegreeOfParallelism,
            CancellationToken = cancellationToken,
        };
        var reporter = progress == null ? null : new ProgressReporter(progress);

        int chunkCount = ChunkCount(iterations, targetError), size = ChunkSize(iterations, targetError);
        var finished = new Totals?[chunkCount];
        int nextToMerge = 0;
        int resultChunks = chunkCount;

        Parallel.For(0, chunkCount, options,
            () => _idle.TryTake(out var worker) ? worker : NewWorker(),
            (chunk, state, worker) =>
            {
                var totals = FightChunk(worker, chunk, size, duration, iterations, targetCount, firstSeed, fight, fightDamage, fightDps, 0, cancellationToken);
                lock (finished)
                {
                    finished[chunk] = totals;
                    while (nextToMerge < resultChunks && finished[nextToMerge] is { } next)
                    {
                        total.Merge(next);
                        finished[nextToMerge++] = null;
                        var moments = total.ErrorMoments;
                        merged?.Invoke(moments);
                        if (moments.Reached(targetError))
                        {
                            resultChunks = nextToMerge;
                            state.Stop();
                        }
                    }
                }
                reporter?.FightsDone((int)totals.Count);
                return worker;
            },
            worker => _idle.Add(worker));
        reporter?.Finish((int)total.Count);
        int? typical = total.Report.TypicalFight();
        return Result(total, fightDamage, fightDps, duration, targetError,
            rollTypicalFight && typical is { } t ? RollFight(t, duration, targetCount, firstSeed, fight) : null);
    }

    public static int ChunkCount(int iterations, double targetError = 0) =>
        (iterations + ChunkSize(iterations, targetError) - 1) / ChunkSize(iterations, targetError);

    private static int ChunkSize(int iterations, double targetError) =>
        Math.Min(Math.Clamp(iterations / 100, 1, MaxProgressBatch), targetError > 0 ? DpsMoments.TargetErrorMinimumFights : MaxProgressBatch);

    public MonteCarloChunk RunChunk(int chunk, SimTime duration, int iterations, int targetCount = 1, int firstSeed = 1,
        bool keepFightDamage = false, CancellationToken cancellationToken = default, FightOptions? fight = null, double targetError = 0)
    {
        var worker = _idle.TryTake(out var idle) ? idle : NewWorker();
        try
        {
            int size = ChunkSize(iterations, targetError), start = chunk * size, fights = Math.Min(iterations, start + size) - start;
            double[]? fightDamage = keepFightDamage ? new double[fights] : null;
            var fightDps = new double[fights];
            var totals = FightChunk(worker, chunk, size, duration, iterations, targetCount, firstSeed, fight ?? FightOptions.Default,
                fightDamage, fightDps, start, cancellationToken);
            return totals.ToChunk(chunk, fightDamage ?? [], fightDps);
        }
        finally
        {
            _idle.Add(worker);
        }
    }

    public static MonteCarloResult Combine(IReadOnlyList<MonteCarloChunk> chunks, SimTime duration, int iterations,
        bool keepFightDamage = false, double targetError = 0)
    {
        string wanted = targetError > 0
            ? $"A run of at most {iterations} fights to a {targetError}% error has its chunks in order, up to the first at which the error is reached, or all {ChunkCount(iterations, targetError)}."
            : $"A run of {iterations} fights has {ChunkCount(iterations)} chunks, in order.";
        if (chunks.Where((c, i) => c.Index != i).Any()) throw new ArgumentException(wanted, nameof(chunks));
        var total = new Totals();
        bool reached = false;
        foreach (var chunk in chunks)
        {
            if (reached) throw new ArgumentException(wanted, nameof(chunks));
            total.Merge(Totals.From(chunk));
            reached = total.ErrorMoments.Reached(targetError);
        }
        if (!reached && chunks.Count != ChunkCount(iterations, targetError)) throw new ArgumentException(wanted, nameof(chunks));
        double[]? fightDamage = keepFightDamage ? chunks.SelectMany(c => c.FightDamage).ToArray() : null;
        return Result(total, fightDamage, chunks.SelectMany(c => c.FightDps).ToArray(), duration, targetError);
    }

    private static Totals FightChunk(Worker worker, int chunk, int size, SimTime duration, int iterations, int targetCount, int firstSeed,
        FightOptions fight, double[]? fightDamage, double[] fightDps, int offset, CancellationToken cancellationToken)
    {
        int seconds = (int)Math.Ceiling(Math.Max(1.0, fight.LongestLength(duration).TotalSeconds));
        var totals = new Totals();
        int end = Math.Min(iterations, (chunk + 1) * size);
        for (int i = chunk * size; i < end; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = fight.Length(duration, firstSeed + i);
            var (damage, fightEnd) = Fight(worker, length, targetCount, firstSeed + i, i, seconds, fight, totals);
            double lengthSeconds = Math.Max(1.0, fightEnd.TotalSeconds);
            totals.Add(damage / lengthSeconds, damage, lengthSeconds);
            fightDps[i - offset] = damage / lengthSeconds;
            if (fightDamage != null) fightDamage[i - offset] = damage;
        }
        return totals;
    }

    public RolledFight RollFight(int fight, SimTime duration, int targetCount = 1, int firstSeed = 1, FightOptions? options = null)
    {
        options ??= FightOptions.Default;
        var worker = _idle.TryTake(out var idle) ? idle : NewWorker();
        try
        {
            int seconds = (int)Math.Ceiling(Math.Max(1.0, options.LongestLength(duration).TotalSeconds));
            worker.Recorder.KeepFight = true;
            Fight(worker, options.Length(duration, firstSeed + fight), targetCount, firstSeed + fight, fight, seconds, options, new Totals());
            return worker.Recorder.Fight;
        }
        finally
        {
            worker.Recorder.KeepFight = false;
            _idle.Add(worker);
        }
    }

    public AplFightTrace TraceFight(int fight, SimTime duration, int targetCount = 1, int firstSeed = 1, FightOptions? options = null)
    {
        options ??= FightOptions.Default;
        var hero = _newHero();
        var program = AplProgram.BindTraced(_actions, hero);
        var worker = new Worker(hero, program, new FightRecorder(hero)) { Recorder = { KeepFight = true } };
        int seconds = (int)Math.Ceiling(Math.Max(1.0, options.LongestLength(duration).TotalSeconds));
        var (_, end) = Fight(worker, options.Length(duration, firstSeed + fight), targetCount, firstSeed + fight, fight, seconds, options, new Totals());
        return program.Log!.Trace(end.TotalSeconds, worker.Recorder.Fight.Casts);
    }

    private static MonteCarloResult Result(Totals total, double[]? fightDamage, double[] fightDps, SimTime duration, double targetError,
        RolledFight? rolled = null)
    {
        int fights = (int)total.Count;
        double totalSeconds = total.Count > 0 ? total.LengthSum / total.Count : Math.Max(1.0, duration.TotalSeconds);
        var abilityDps = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (ability, totalDmg) in total.AbilityDamage)
        {
            abilityDps[ability] = (totalDmg / fights) / totalSeconds;
        }
        double trashPartyDamage = total.Report.PartyDamage - total.Report.PartyBossFightDamage;
        var health = total.Report.Health;
        double seconds = Math.Max(1.0, total.LengthSum);
        bool external = health.External.Count > 0;

        return new MonteCarloResult
        {
            MeanDps = total.Mean,
            MinDps = total.Min,
            MaxDps = total.Max,
            StandardDeviation = Math.Sqrt(total.M2 / total.Count),
            TotalMeanDamage = total.Count > 0 ? total.DamageSum / total.Count : 0,
            AbilityDpsBreakdown = abilityDps,
            IterationDamage = fightDamage?[..fights] ?? [],
            Distribution = DpsDistribution.Of(fightDps[..fights]),
            Iterations = fights,
            TargetError = targetError > 0 ? targetError : null,
            DurationSeconds = totalSeconds,
            Timeline = total.Report.Timeline(),
            Abilities = total.Report.Abilities(totalSeconds),
            Buffs = total.Report.Buffs(totalSeconds),
            Casts = rolled?.Casts ?? total.Report.Casts(),
            TypicalFight = total.Report.TypicalFight(),
            Hits = rolled?.Hits ?? [],
            Spirit = total.Report.Spirit(),
            PrimaryTargetDps = total.LengthSum > 0 ? total.Report.PrimaryDamage / total.LengthSum : 0,
            BossDps = BossFighting(total) ? total.Report.BossDamage / total.Report.BossSeconds : 0,
            BossFightDps = BossFighting(total) ? total.Report.BossFightDamage / total.Report.BossSeconds : 0,
            PartyDps = total.Report.PartyDamage > 0 && total.LengthSum > 0 ? total.Report.PartyDamage / total.LengthSum : null,
            GroupDamageShare = total.Report.PartyDamage > 0 ? total.Report.HeroPartyDamage / total.Report.PartyDamage : null,
            GroupDamageShareBossFights = total.Report.PartyBossFightDamage > 0
                ? total.Report.HeroPartyBossFightDamage / total.Report.PartyBossFightDamage : null,
            GroupDamageShareTrash = trashPartyDamage > total.Report.PartyDamage * 1e-9
                ? (total.Report.HeroPartyDamage - total.Report.HeroPartyBossFightDamage) / trashPartyDamage : null,
            MeanDtps = health.MeanDtps(seconds),
            MeanUnmitigatedDtps = health.MeanUnmitigatedDtps(seconds),
            MeanHps = health.MeanHps(seconds),
            MeanRawHps = health.MeanRawHps(seconds),
            OverhealShare = health.OverhealShare(),
            DamageTaken = health.DamageTaken(fights),
            Healing = health.HealingRows(fights, name => total.Report.Sources.TryGetValue(name, out var source) ? source.Casts : 0),
            Deaths = health.Deaths(fights),
            PartyDeaths = health.PartyDeaths(fights),
            PartyDamageTaken = health.PartyDamageTaken(fights, seconds),
            MeanPartyDtps = health.MeanPartyDtps(seconds),
            HealthTimeline = total.Report.HealthTimeline(),
            HitsTaken = rolled?.HitsTaken,
            Heals = rolled?.Heals,
            DeathEvents = rolled?.Deaths,
            MeanExternalHealingRequired = external ? health.External.Mean : null,
            MeanExternalHealingRequiredShare = external ? health.ExternalShare.Mean : null,
            ExternalHealingRequiredStandardDeviation = external ? health.External.StandardDeviation : null,
            ExternalHealingRequiredShareStandardDeviation = external ? health.ExternalShare.StandardDeviation : null,
            ExternalHealingTimeline = health.ExternalHealingTimeline(),
            ExternalHealingInterval = external ? health.ExternalInterval : null,
            HeroSeries = health.Series(),
            HpsDistribution = health.Healing.Count > 0 ? DpsDistribution.Of(health.FightHps) : null,
        };
    }

    private static bool BossFighting(Totals total) =>
        total.Report.BossSeconds > 0 && total.Report.BossSeconds < total.LengthSum * 0.999;

    private Worker NewWorker()
    {
        var hero = _newHero();
        return new Worker(hero, _actions.Bind(hero), new FightRecorder(hero));
    }

    private static (double Damage, SimTime End) Fight(Worker worker, SimTime duration, int targetCount, int seed, int fight, int seconds,
        FightOptions options, Totals totals)
    {
        var hero = worker.Hero;
        var ctx = new SimulationContext(hero)
        {
            Reactions = options.ReactionDelays ? ReactionDelays.Measured : null,
            ProcReactionTime = SimTime.FromSeconds(options.ProcReactionSeconds),
            Deaths = options.Deaths,
        };
        ctx.SeedRolls(seed);
        hero.ResetForIteration();
        worker.Recorder.Begin(fight, seconds, totals.Report);
        hero.BeginFight(ctx);
        if (options.StartingSpirit > 0) hero.GainResource(Hero.SpiritPoints, options.StartingSpirit, ctx);
        ctx.MakeParty(options.Party);
        if (options.IncomingDamage && hero.Record.Role == Domain.Role.Tank) _ = new ExternalHealing(ctx, options.ExternalHealingInterval);
        ctx.FightEnd = duration;

        double targetSeconds, bossSeconds;
        IReadOnlyList<PartyEnemy>? party = null;
        var end = duration;
        if (options.Dungeon is { } dungeon)
        {
            worker.Recorder.WatchTargets(ctx);
            (end, targetSeconds, bossSeconds, party) = new DungeonFight(hero, ctx, dungeon, options.VarianceScale(seed),
                (until, stop) => RunUntil(worker, ctx, until, stop), options.IncomingDamage, options.Pattern).Run();
        }
        else
        {
            if (!options.Boss) foreach (var aura in hero.BossAuras) hero.Auras.Remove(aura, SimTime.Zero);
            ctx.Boss = options.Boss;
            for (int i = 1; i <= targetCount; i++)
            {
                var enemy = ctx.AddEnemy(100 + i, i, $"Training Dummy {i}", maxHealth: TrainingDummyHealth);
                enemy.IsBoss = options.Boss;
                enemy.IsTrainingDummy = true;
                if (options.HealthFollowsTime) enemy.FollowTime(ctx, SimTime.Zero, duration);
            }
            ctx.Player.CurrentTarget = ctx.AllEnemies.First();
            worker.Recorder.WatchTargets(ctx);
            if (options.IncomingDamage && hero.Record.Role is Role.Tank or Role.Healer && DifficultyScaling.WithDifficulty(options.EnemyDifficulty) is { } difficulty)
                DamagePatternHits.BeginTraining(ctx, options.Pattern, ctx.AllEnemies[0], difficulty);
            RunUntil(worker, ctx, duration);
            targetSeconds = targetCount * duration.TotalSeconds;
            bossSeconds = options.Boss ? duration.TotalSeconds : 0;
        }

        hero.Auras.FinalizeUptimes(end);
        worker.Recorder.End(end, targetSeconds, bossSeconds, party);

        foreach (var (ability, dmg) in ctx.AbilityDamage)
        {
            totals.AbilityDamage.TryGetValue(ability, out double cur);
            totals.AbilityDamage[ability] = cur + dmg;
        }
        return (ctx.TotalDamage, end);
    }

    private const double TrainingDummyHealth = 100_000_000;

    private static void RunUntil(Worker worker, SimulationContext ctx, SimTime end) => RunUntil(worker, ctx, end, null);

    private static bool RunUntil(Worker worker, SimulationContext ctx, SimTime end, Func<bool>? stop)
    {
        var hero = worker.Hero;
        var program = worker.Program;
        while (ctx.CurrentTime < end)
        {
            if (stop != null && stop()) return true;
            program.TryInterrupt(ctx);
            var hold = program.HoldOf(ctx);
            bool acted = Decides(program, hold) && program.TryAct(ctx);
            NoteHold(hero, ctx);

            var next = NextDecisionTime(hero, ctx);
            if (!acted && next <= ctx.CurrentTime)
            {
                next = program.NextDecision(ctx);
            }
            else if (program.HoldOf(ctx) is var after && Decides(program, after))
            {
                var decision = acted ? ctx.CurrentTime : program.NextDecision(ctx, after);
                if (decision < next) next = decision;
            }
            var interrupt = program.NextInterruptCheck(ctx);
            if (interrupt < next) next = interrupt;
            if (ctx.RunUntil(next < end ? next : end, stop)) return true;
        }
        return stop != null && stop();
    }

    private static bool Decides(AplProgram program, AplDecisionHold hold) => hold switch
    {
        AplDecisionHold.GlobalCooldown => program.HasOffGcdActions || program.HasAutoAttacks,
        AplDecisionHold.Cast => program.HasWhileCastingActions,
        _ => true,
    };

    private static SimTime GcdOrReactionEnd(Hero hero, SimulationContext ctx) =>
        ctx.ReactionEndTime > hero.GlobalCooldownEndTime ? ctx.ReactionEndTime : hero.GlobalCooldownEndTime;

    private static void NoteHold(Hero hero, SimulationContext ctx)
    {
        if (ctx.Reactions == null) return;
        var (end, hold) = (hero.GlobalCooldownEndTime, ReactionHold.GlobalCooldown);
        if (hero.CurrentCast is { } cast && cast.EndTime >= end) (end, hold) = (cast.EndTime, ReactionHold.CastTime);
        if (hero.CurrentChannel is { } channel && channel.Ticks.End >= end)
        {
            (end, hold) = (channel.Ticks.End, channel.Ability.ChannelQueuesNextCast ? ReactionHold.CastTime : ReactionHold.Channel);
        }
        if (end > ctx.CurrentTime) ctx.HoldEnds(end, hold);
    }

    private static SimTime NextDecisionTime(Hero hero, SimulationContext ctx)
    {
        var next = GcdOrReactionEnd(hero, ctx);
        if (hero.CurrentCast != null && hero.CurrentCast.EndTime > next) next = hero.CurrentCast.EndTime;
        if (hero.CurrentChannel != null && hero.CurrentChannel.Ticks.End > next) next = hero.CurrentChannel.Ticks.End;
        return next;
    }

    public const int MaxProgressBatch = 1000;

    private sealed record Worker(Hero Hero, AplProgram Program, FightRecorder Recorder);

    private sealed class ProgressReporter(Action<int> progress)
    {
        private int _completed;
        private int _reported;

        public void FightsDone(int fights) => Report(Interlocked.Add(ref _completed, fights));

        public void Finish(int iterations) => Report(iterations);

        private void Report(int completed)
        {
            lock (this)
            {
                if (completed <= _reported) return;
                _reported = completed;
                progress(completed);
            }
        }
    }

    private sealed class Totals
    {
        public long Count;
        public double Mean;
        public double M2;
        public double Min = double.PositiveInfinity;
        public double Max = double.NegativeInfinity;
        public double DamageSum, LengthSum;
        public readonly Dictionary<string, double> AbilityDamage = new(StringComparer.OrdinalIgnoreCase);
        public readonly FightRecorder.Tally Report;

        public Totals() : this(new FightRecorder.Tally()) { }

        public Totals(FightRecorder.Tally report) => Report = report;

        public void Add(double dps, double damage, double seconds)
        {
            DamageSum += damage;
            LengthSum += seconds;
            Count++;
            double delta = dps - Mean;
            Mean += delta / Count;
            M2 += delta * (dps - Mean);
            Min = Math.Min(Min, dps);
            Max = Math.Max(Max, dps);
        }

        public DpsMoments Moments => new(Count, Mean, M2);

        public TargetErrorMoments ErrorMoments => Report.Health.ExternalErrorMoments(LengthSum) ?? Moments;

        public void Merge(Totals other)
        {
            if (other.Count == 0) return;
            (Count, Mean, M2) = Moments.Merge(other.Moments);
            DamageSum += other.DamageSum;
            LengthSum += other.LengthSum;
            Min = Math.Min(Min, other.Min);
            Max = Math.Max(Max, other.Max);
            foreach (var (ability, damage) in other.AbilityDamage)
            {
                AbilityDamage.TryGetValue(ability, out double cur);
                AbilityDamage[ability] = cur + damage;
            }
            Report.Merge(other.Report);
        }

        public MonteCarloChunk ToChunk(int index, double[] fightDamage, double[] fightDps) => new()
        {
            Index = index,
            Count = Count,
            Mean = Mean,
            M2 = M2,
            Min = Min,
            Max = Max,
            DamageSum = DamageSum,
            LengthSum = LengthSum,
            AbilityDamage = new Dictionary<string, double>(AbilityDamage, StringComparer.OrdinalIgnoreCase),
            FightDamage = fightDamage,
            FightDps = fightDps,
            Report = Report.ToTotals(),
            ErrorMoments = ErrorMoments,
        };

        public static Totals From(MonteCarloChunk chunk)
        {
            var totals = new Totals(FightRecorder.Tally.From(chunk.Report))
            {
                Count = chunk.Count,
                Mean = chunk.Mean,
                M2 = chunk.M2,
                Min = chunk.Min,
                Max = chunk.Max,
                DamageSum = chunk.DamageSum,
                LengthSum = chunk.LengthSum,
            };
            foreach (var (ability, damage) in chunk.AbilityDamage) totals.AbilityDamage[ability] = damage;
            return totals;
        }
    }
}
