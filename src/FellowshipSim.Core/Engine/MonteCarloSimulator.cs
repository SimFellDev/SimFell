using System.Collections.Concurrent;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Engine;

public class MonteCarloSimulator
{
    public const int DefaultIterations = 100;

    public const int CoreShareNumerator = 4;

    public const int CoreShareDenominator = 5;

    private const int ProgressReports = 100;

    private const double WholeFightShare = 0.999;

    private const double LeastTrashDamageShare = 1e-9;

    private const int TrainingDummyIdBase = 100;

    private readonly record struct FightOutcome(double Damage, SimTime End);

    private readonly record struct FoughtFight(SimulationContext Context, SimTime End);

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

    public static int DefaultDegreeOfParallelism => Math.Max(1, Environment.ProcessorCount * CoreShareNumerator / CoreShareDenominator);

    public MonteCarloResult Run(SimTime duration, int iterations = DefaultIterations, int targetCount = 1, FightSeeds? seeds = null,
        int? degreeOfParallelism = null, bool keepFightDamage = false, Action<int>? progress = null,
        CancellationToken cancellationToken = default, FightOptions? fight = null, bool rollTypicalFight = false,
        double targetError = 0, Action<TargetErrorMoments>? merged = null)
    {
        fight ??= FightOptions.Default;
        var ofRun = seeds ?? FightSeeds.New();
        var fightDamage = keepFightDamage ? new double[iterations] : null;
        var fightDps = new double[iterations];
        var total = new Totals();
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = degreeOfParallelism ?? DefaultDegreeOfParallelism,
            CancellationToken = cancellationToken,
        };
        var reporter = progress == null ? null : new ProgressReporter(progress);

        var chunkCount = ChunkCount(iterations, targetError);
        var size = ChunkSize(iterations, targetError);
        var finished = new Totals?[chunkCount];
        var nextToMerge = 0;
        var resultChunks = chunkCount;

        Parallel.For(0, chunkCount, options,
            () => _idle.TryTake(out var worker) ? worker : NewWorker(),
            (chunk, state, worker) =>
            {
                var totals = FightChunk(worker, chunk, size, duration, iterations, targetCount, ofRun, fight, fightDamage, fightDps, 0, cancellationToken);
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
        var typical = total.Report.TypicalFight();
        return Result(total, fightDamage, fightDps, duration, targetError, ofRun,
            rollTypicalFight && typical is { } typicalFight ? RollFight(typicalFight, duration, ofRun, targetCount, fight) : null);
    }

    public static int ChunkCount(int iterations, double targetError = 0) =>
        (iterations + ChunkSize(iterations, targetError) - 1) / ChunkSize(iterations, targetError);

    private static int ChunkSize(int iterations, double targetError) =>
        Math.Min(Math.Clamp(iterations / ProgressReports, 1, MaxProgressBatch), targetError > 0 ? DpsMoments.TargetErrorMinimumFights : MaxProgressBatch);

    public MonteCarloChunk RunChunk(int chunk, SimTime duration, int iterations, FightSeeds seeds, int targetCount = 1,
        bool keepFightDamage = false, CancellationToken cancellationToken = default, FightOptions? fight = null, double targetError = 0)
    {
        var worker = _idle.TryTake(out var idle) ? idle : NewWorker();
        try
        {
            var size = ChunkSize(iterations, targetError);
            var start = chunk * size;
            var fights = Math.Min(iterations, start + size) - start;
            var fightDamage = keepFightDamage ? new double[fights] : null;
            var fightDps = new double[fights];
            var totals = FightChunk(worker, chunk, size, duration, iterations, targetCount, seeds, fight ?? FightOptions.Default,
                fightDamage, fightDps, start, cancellationToken);
            return totals.ToChunk(chunk, fightDamage ?? [], fightDps);
        }
        finally
        {
            _idle.Add(worker);
        }
    }

    public static MonteCarloResult Combine(IReadOnlyList<MonteCarloChunk> chunks, SimTime duration, int iterations, FightSeeds seeds,
        bool keepFightDamage = false, double targetError = 0)
    {
        var wanted = targetError > 0
            ? $"A run of at most {iterations} fights to a {targetError}% error has its chunks in order, up to the first at which the error is reached, or all {ChunkCount(iterations, targetError)}."
            : $"A run of {iterations} fights has {ChunkCount(iterations)} chunks, in order.";
        if (chunks.Where((c, i) => c.Index != i).Any()) throw new ArgumentException(wanted, nameof(chunks));
        var total = new Totals();
        var reached = false;
        foreach (var chunk in chunks)
        {
            if (reached) throw new ArgumentException(wanted, nameof(chunks));
            total.Merge(Totals.From(chunk));
            reached = total.ErrorMoments.Reached(targetError);
        }
        if (!reached && chunks.Count != ChunkCount(iterations, targetError)) throw new ArgumentException(wanted, nameof(chunks));
        var fightDamage = keepFightDamage ? chunks.SelectMany(c => c.FightDamage).ToArray() : null;
        return Result(total, fightDamage, chunks.SelectMany(c => c.FightDps).ToArray(), duration, targetError, seeds);
    }

    public FightMeasures RunMeasures(int firstFight, int fights, SimTime duration, FightSeeds seeds, int targetCount = 1,
        CancellationToken cancellationToken = default, FightOptions? fight = null)
    {
        fight ??= FightOptions.Default;
        var worker = _idle.TryTake(out var idle) ? idle : NewWorker();
        try
        {
            var longest = (int)Math.Ceiling(Math.Max(1.0, fight.LongestLength(duration).TotalSeconds));
            var recorder = worker.Measures;
            recorder.BeginChunk();
            var (dps, ehrps, hps) = (new double[fights], new double[fights], new double[fights]);
            var seconds = 0.0;
            for (var i = 0; i < fights; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var seed = seeds[firstFight + i];
                var (ctx, end) = Fight(worker, recorder, fight.Length(duration, seed), targetCount, seed, firstFight + i, longest, fight);
                var length = Math.Max(1.0, end.TotalSeconds);
                seconds += length;
                (dps[i], ehrps[i], hps[i]) = (ctx.TotalDamage / length, recorder.Ehrps, recorder.Hps);
            }
            return new FightMeasures(dps, recorder.HasEhrps ? ehrps : null, recorder.HasHealing ? hps : null, recorder.UnmitigatedDamage, recorder.DamageTaken, seconds);
        }
        finally
        {
            _idle.Add(worker);
        }
    }

    private static Totals FightChunk(Worker worker, int chunk, int size, SimTime duration, int iterations, int targetCount, FightSeeds seeds,
        FightOptions fight, double[]? fightDamage, double[] fightDps, int offset, CancellationToken cancellationToken)
    {
        var seconds = (int)Math.Ceiling(Math.Max(1.0, fight.LongestLength(duration).TotalSeconds));
        var totals = new Totals();
        var end = Math.Min(iterations, (chunk + 1) * size);
        for (var i = chunk * size; i < end; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var seed = seeds[i];
            var (damage, fightEnd) = Record(worker, fight.Length(duration, seed), targetCount, seed, i, seconds, fight, totals);
            var lengthSeconds = Math.Max(1.0, fightEnd.TotalSeconds);
            totals.Add(damage / lengthSeconds, damage, lengthSeconds);
            fightDps[i - offset] = damage / lengthSeconds;
            if (fightDamage != null) fightDamage[i - offset] = damage;
        }
        return totals;
    }

    public RolledFight RollFight(int fight, SimTime duration, FightSeeds seeds, int targetCount = 1, FightOptions? options = null)
    {
        options ??= FightOptions.Default;
        var worker = _idle.TryTake(out var idle) ? idle : NewWorker();
        try
        {
            var seconds = (int)Math.Ceiling(Math.Max(1.0, options.LongestLength(duration).TotalSeconds));
            worker.Recorder.KeepFight = true;
            Record(worker, options.Length(duration, seeds[fight]), targetCount, seeds[fight], fight, seconds, options, new Totals());
            return worker.Recorder.Fight;
        }
        finally
        {
            worker.Recorder.KeepFight = false;
            _idle.Add(worker);
        }
    }

    public AplFightTrace TraceFight(int fight, SimTime duration, FightSeeds seeds, int targetCount = 1, FightOptions? options = null)
    {
        options ??= FightOptions.Default;
        var hero = _newHero();
        var program = AplProgram.BindTraced(_actions, hero);
        var worker = new Worker(hero, program) { Recorder = { KeepFight = true } };
        var seconds = (int)Math.Ceiling(Math.Max(1.0, options.LongestLength(duration).TotalSeconds));
        var (_, end) = Record(worker, options.Length(duration, seeds[fight]), targetCount, seeds[fight], fight, seconds, options, new Totals());
        return program.Log!.Trace(end.TotalSeconds, worker.Recorder.Fight.Casts);
    }

    private static MonteCarloResult Result(Totals total, double[]? fightDamage, double[] fightDps, SimTime duration, double targetError,
        FightSeeds seeds, RolledFight? rolled = null)
    {
        var fights = (int)total.Count;
        var totalSeconds = total.Count > 0 ? total.LengthSum / total.Count : Math.Max(1.0, duration.TotalSeconds);
        var trashPartyDamage = total.Report.PartyDamage - total.Report.PartyBossFightDamage;
        var health = total.Report.Health;
        var seconds = Math.Max(1.0, total.LengthSum);
        var external = health.External.Count > 0;

        return new MonteCarloResult
        {
            Seeds = seeds,
            MeanDps = total.Mean,
            MinDps = total.Min,
            MaxDps = total.Max,
            StandardDeviation = Math.Sqrt(total.SquaredDeviations / total.Count),
            TotalMeanDamage = total.Count > 0 ? total.DamageSum / total.Count : 0,
            AbilityDpsBreakdown = MonteCarloResult.DpsByName(total.AbilityDamage, fights, totalSeconds),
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
            GroupDamageShareTrash = trashPartyDamage > total.Report.PartyDamage * LeastTrashDamageShare
                ? (total.Report.HeroPartyDamage - total.Report.HeroPartyBossFightDamage) / trashPartyDamage : null,
            MeanDtps = health.MeanDtps(seconds),
            MeanUnmitigatedDtps = health.MeanUnmitigatedDtps(seconds),
            MeanHps = health.MeanHps(seconds),
            MeanRawHps = health.MeanRawHps(seconds),
            OverhealShare = health.OverhealShare(),
            HealingByTarget = health.ByTarget(seconds),
            Tank = health.Tank(seconds, fights),
            Dtps = health.Dtps(seconds),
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
            HealingDeficit = health.HealingDeficit(seconds),
            HeroSeries = health.Series(),
            HpsDistribution = health.Healing.Count > 0 ? DpsDistribution.Of(health.FightHps) : null,
        };
    }

    private static bool BossFighting(Totals total) =>
        total.Report.BossSeconds > 0 && total.Report.BossSeconds < total.LengthSum * WholeFightShare;

    private Worker NewWorker()
    {
        var hero = _newHero();
        return new Worker(hero, _actions.Bind(hero));
    }

    private static FightOutcome Record(Worker worker, SimTime duration, int targetCount, FightSeed seed, int fight, int seconds,
        FightOptions options, Totals totals)
    {
        worker.Recorder.Into = totals.Report;
        var (ctx, end) = Fight(worker, worker.Recorder, duration, targetCount, seed, fight, seconds, options);
        foreach (var (source, damage) in ctx.AbilityDamage) totals.AddAbilityDamage(source, damage);
        return new FightOutcome(ctx.TotalDamage, end);
    }

    private static FoughtFight Fight(Worker worker, IFightRecorder recorder, SimTime duration, int targetCount, FightSeed seed, int fight, int seconds,
        FightOptions options)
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
        recorder.Begin(fight, seconds);
        hero.BeginFight(ctx);
        if (options.StartingSpirit > 0) hero.GainResource(Hero.SpiritPoints, options.StartingSpirit, ctx);
        ctx.MakeParty(options.Party, options.PartyRecords);
        ctx.UseComposition(options.Composition, options.CompositionDifficulty);
        if (options.IncomingDamage && hero.Record.Role == Role.Tank) _ = new ExternalHealing(ctx);
        if (options.IncomingDamage && hero.Record.Role == Role.Healer) _ = new HealingDeficit(ctx);
        ctx.FightEnd = duration;

        double targetSeconds;
        double bossSeconds;
        IReadOnlyList<PartyEnemy>? party = null;
        var end = duration;
        if (options.Dungeon is { } dungeon)
        {
            recorder.WatchTargets(ctx);
            (end, targetSeconds, bossSeconds, party) = new DungeonFight(hero, ctx, dungeon, options.VarianceScale(seed),
                (until, stop) => RunUntil(worker, ctx, until, stop), options.IncomingDamage, options.Pattern).Run();
        }
        else
        {
            if (!options.Boss) foreach (var aura in hero.BossAuras) hero.Auras.Remove(aura, SimTime.Zero);
            ctx.Boss = options.Boss;
            for (var i = 1; i <= targetCount; i++)
            {
                var enemy = ctx.AddEnemy(TrainingDummyIdBase + i, i, $"Training Dummy {i}", maxHealth: TrainingDummyHealth);
                enemy.IsBoss = options.Boss;
                enemy.CrowdControlImmune = CrowdControlImmunity.Of(null, options.Boss);
                enemy.IsTrainingDummy = true;
                if (options.HealthFollowsTime) enemy.FollowTime(ctx, SimTime.Zero, duration);
            }
            ctx.Player.CurrentTarget = ctx.AllEnemies.First();
            recorder.WatchTargets(ctx);
            if (options.IncomingDamage && hero.Record.Role is Role.Tank or Role.Healer && DifficultyScaling.WithDifficulty(options.EnemyDifficulty) is { } difficulty)
                DamagePatternHits.BeginTraining(ctx, options.Pattern, ctx.AllEnemies[0], difficulty);
            RunUntil(worker, ctx, duration);
            targetSeconds = targetCount * duration.TotalSeconds;
            bossSeconds = options.Boss ? duration.TotalSeconds : 0;
        }

        hero.Auras.FinalizeUptimes(end);
        recorder.End(end, targetSeconds, bossSeconds, party);
        return new FoughtFight(ctx, end);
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
            var acted = Decides(program, hold) && program.TryAct(ctx);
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

    private sealed record Worker(Hero Hero, AplProgram Program)
    {
        public FightRecorder Recorder => field ??= new FightRecorder(Hero);

        public MeasureRecorder Measures => field ??= new MeasureRecorder(Hero);
    }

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
        public double SquaredDeviations;
        public double Min = double.PositiveInfinity;
        public double Max = double.NegativeInfinity;
        public double DamageSum, LengthSum;
        public readonly List<SourceDamage> AbilityDamage = [];
        private readonly Dictionary<TallyName, int> _abilityDamageSlots = new();
        public readonly FightRecorder.Tally Report;

        public Totals() : this(new FightRecorder.Tally()) { }

        public Totals(FightRecorder.Tally report) => Report = report;

        public void Add(double dps, double damage, double seconds)
        {
            DamageSum += damage;
            LengthSum += seconds;
            Count++;
            var delta = dps - Mean;
            Mean += delta / Count;
            SquaredDeviations += delta * (dps - Mean);
            Min = Math.Min(Min, dps);
            Max = Math.Max(Max, dps);
        }

        public void AddAbilityDamage(TallyName source, double damage)
        {
            var known = _abilityDamageSlots.TryGetValue(source.Folded, out var slot);
            SetAbilityDamage(source, (known ? AbilityDamage[slot].Damage : 0.0) + damage);
        }

        public void SetAbilityDamage(TallyName source, double damage)
        {
            if (_abilityDamageSlots.TryGetValue(source.Folded, out var slot))
            {
                AbilityDamage[slot] = AbilityDamage[slot] with { Damage = damage };
                return;
            }
            _abilityDamageSlots[source.Folded] = AbilityDamage.Count;
            AbilityDamage.Add(new SourceDamage(source, damage));
        }

        public DpsMoments Moments => new(Count, Mean, SquaredDeviations);

        public TargetErrorMoments ErrorMoments => Report.Health.ExternalErrorMoments(LengthSum) ?? Moments;

        public void Merge(Totals other)
        {
            if (other.Count == 0) return;
            (Count, Mean, SquaredDeviations) = Moments.Merge(other.Moments);
            DamageSum += other.DamageSum;
            LengthSum += other.LengthSum;
            Min = Math.Min(Min, other.Min);
            Max = Math.Max(Max, other.Max);
            foreach (var (source, damage) in other.AbilityDamage) AddAbilityDamage(source, damage);
            Report.Merge(other.Report);
        }

        public MonteCarloChunk ToChunk(int index, double[] fightDamage, double[] fightDps) => new()
        {
            Index = index,
            Count = Count,
            Mean = Mean,
            SquaredDeviations = SquaredDeviations,
            Min = Min,
            Max = Max,
            DamageSum = DamageSum,
            LengthSum = LengthSum,
            AbilityDamage = MonteCarloChunk.DamageByName(AbilityDamage),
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
                SquaredDeviations = chunk.SquaredDeviations,
                Min = chunk.Min,
                Max = chunk.Max,
                DamageSum = chunk.DamageSum,
                LengthSum = chunk.LengthSum,
            };
            foreach (var (name, damage) in chunk.AbilityDamage) totals.SetAbilityDamage(TallyName.Of(name), damage);
            return totals;
        }
    }
}
