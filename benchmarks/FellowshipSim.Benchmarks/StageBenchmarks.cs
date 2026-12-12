using BenchmarkDotNet.Attributes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Benchmarks;

[MemoryDiagnoser]
public class AplDecisionBenchmarks
{
    private Hero _hero = null!;
    private SimulationContext _ctx = null!;
    private IReadOnlyList<BoundAplStep> _actions = null!;

    [Params(1, 8)]
    public int Targets { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        var (hero, ctx, actions) = Fight.AtMidFight(Targets);
        (_hero, _ctx, _actions) = (hero, ctx, actions.Bind(hero).Actions);
    }

    [Benchmark]
    public int EvaluateActionList()
    {
        var ready = 0;
        foreach (var action in _actions)
        {
            if (action is BoundAplAction ability ? ability.CanExecute(_ctx) : action.ConditionHolds(_ctx)) ready++;
        }
        return ready;
    }
}

[MemoryDiagnoser]
public class AuraBenchmarks
{
    private static readonly AuraDef CritAura = AuraDef.Internal("Benchmark Crit", 10, 1, StatModifier.Add(StatType.CritChance, 0.05));
    private static readonly AuraDef NoStatAura = AuraDef.Internal("Benchmark Marker", 10);

    private Hero _hero = null!;
    private SimulationContext _ctx = null!;
    private Hero _noCooldowns = null!;
    private SimulationContext _noCooldownsCtx = null!;

    [GlobalSetup]
    public void GlobalSetup()
    {
        (_hero, _ctx, _) = Fight.AtMidFight(1);
        (_noCooldowns, _noCooldownsCtx, _) = Fight.AtMidFight(1);
        _noCooldowns.Cooldowns.Clear();
    }

    [Benchmark]
    public double ApplyRemoveCritAura() => ApplyRemove(_hero, _ctx, CritAura);

    [Benchmark]
    public double ApplyRemoveNoStatAura() => ApplyRemove(_hero, _ctx, NoStatAura);

    [Benchmark]
    public double ApplyRemoveNoStatAuraNoCooldowns() => ApplyRemove(_noCooldowns, _noCooldownsCtx, NoStatAura);

    public static double ApplyRemove(Hero hero, SimulationContext ctx, AuraDef def)
    {
        var now = ctx.CurrentTime;
        hero.Auras.Apply(def, now);
        var during = hero.GetHaste(now) + hero.CritChance(now);
        hero.Auras.Remove(def, now);
        return during + hero.GetHaste(now) + hero.CritChance(now);
    }
}

[MemoryDiagnoser]
public class HasteAuraBenchmarks
{
    private const int ChangesPerIteration = 2048;
    private static readonly AuraDef HasteAura = AuraDef.Internal("Benchmark Haste", 10, 1, StatModifier.Add(StatType.Haste, 0.1));

    private Hero _hero = null!;
    private SimulationContext _ctx = null!;

    [IterationSetup]
    public void IterationSetup() => (_hero, _ctx, _) = Fight.AtMidFight(1);

    [Benchmark]
    [InvocationCount(ChangesPerIteration)]
    public double ApplyRemoveHasteAura() => AuraBenchmarks.ApplyRemove(_hero, _ctx, HasteAura);
}

[MemoryDiagnoser]
public class HitBenchmarks
{
    private const int HitsPerIteration = 2048;
    private const double HitDamage = 1000.0;

    private Hero _hero = null!;
    private SimulationContext _ctx = null!;
    private Ability _frostBolt = null!;
    private EnemyTarget _target = null!;

    [Params(1, 8)]
    public int Targets { get; set; }

    [IterationSetup]
    public void IterationSetup()
    {
        (_hero, _ctx, _) = Fight.AtMidFight(Targets);
        _frostBolt = _hero.GetAbility("Frost Bolt")!;
        _target = _ctx.AllEnemies[0];
    }

    [Benchmark]
    [InvocationCount(HitsPerIteration)]
    public double FrostBoltDealDamage() => _frostBolt.DealDamage(_ctx, _target);

    [Benchmark]
    [InvocationCount(HitsPerIteration)]
    public double ApplyDamageFixedNumbers() =>
        _ctx.ApplyDamage(_hero, _target, HitDamage, _frostBolt.DamageLogId, _frostBolt.TallyName, canCrit: true, critChance: 0.3, critMultiplier: 2.0);

    [Benchmark]
    [InvocationCount(HitsPerIteration)]
    public void DamageDealtFanOut() =>
        _hero.TriggerDamageDealt(new DamageContext(_hero, _target, _frostBolt.DamageLogId, _frostBolt.Name, _frostBolt.TallyName, HitDamage, false, _ctx.CurrentTime, _ctx));

    [Benchmark]
    [InvocationCount(HitsPerIteration)]
    public void DamageDealtFanOutNoTarget() =>
        _hero.TriggerDamageDealt(new DamageContext(_hero, null, _frostBolt.DamageLogId, _frostBolt.Name, _frostBolt.TallyName, 0.0, false, _ctx.CurrentTime, _ctx));
}

[MemoryDiagnoser]
public class EventQueueBenchmarks
{
    private const int Events = 128;
    private const string BenchmarkName = "Benchmark";
    private const int RandomSeed = 7;
    private const double EventWindowSeconds = 30.0;
    private const int CancelledEventMask = 3;
    private const double PeriodicEffectDurationSeconds = 10.0;
    private static readonly Action<SimulationContext> NoOp = static _ => { };

    private SimulationKernel _kernel = null!;
    private SimulationContext _ctx = null!;
    private readonly SimTime[] _times = new SimTime[Events];
    private int _fired;

    [GlobalSetup]
    public void GlobalSetup()
    {
        _kernel = new SimulationKernel();
        _ctx = new SimulationContext(Fight.NewHero());
        var rng = new Random(RandomSeed);
        for (var i = 0; i < Events; i++) _times[i] = SimTime.FromSeconds(rng.NextDouble() * EventWindowSeconds);
    }

    [Benchmark(OperationsPerInvoke = Events)]
    public int ScheduleCancelDequeue()
    {
        for (var i = 0; i < Events; i++)
        {
            var scheduled = _kernel.ScheduleAt(_times[i], NoOp, BenchmarkName);
            if ((i & CancelledEventMask) == 0) scheduled.Cancel();
        }
        var fired = 0;
        while (_kernel.TryDequeueDue(SimTime.Infinite, out _)) fired++;
        return fired;
    }

    [Benchmark(OperationsPerInvoke = Events)]
    public int ScheduleCapturingClosure()
    {
        for (var i = 0; i < Events; i++)
        {
            var index = i;
            _kernel.ScheduleAt(_times[i], _ => _fired += index, BenchmarkName);
        }
        var fired = 0;
        while (_kernel.TryDequeueDue(SimTime.Infinite, out _)) fired++;
        return fired + _fired;
    }

    [Benchmark]
    public SimTime? PeriodicEffectBeginStop()
    {
        var effect = PeriodicEffect.Begin(_ctx, BenchmarkName, PeriodicEffectDurationSeconds, 1.0, tickOnStart: false, partialFinalTick: true,
            onTick: static (_, _) => { });
        effect.Stop(_ctx);
        return _ctx.Kernel.PeekNextTime();
    }
}
