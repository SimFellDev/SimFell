using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public enum StepEventKind
{
    CastStarted,
    CastCompleted,
    CastCancelled,
    Damage,
    ResourceGained,
    ResourceSpent,
    ResourceOverflow,
    AuraGained,
    AuraRemoved,
}

public readonly record struct StepEvent(SimTime Time, StepEventKind Kind, string Name, double Value = 0, string? Target = null, double CritChance = 0, bool IsCrit = false, int AbilityId = 0);

public sealed class StepDriver
{
    private static readonly SimTime MinStep = new(1);

    private readonly List<StepEvent> _events = new();

    public StepDriver(Hero hero, int seed = 1, int enemyCount = 1)
    {
        Hero = hero;
        Context = new SimulationContext(hero);
        Context.Rng.Seed((ulong)seed);
        hero.ResetForIteration();
        hero.BeginFight(Context);
        for (var i = 1; i <= enemyCount; i++) AddEnemy();
        Subscribe();
    }

    public Hero Hero { get; }
    public SimulationContext Context { get; }
    public SimTime Now => Context.CurrentTime;

    public EnemyTarget Enemy => Context.AllEnemies[0];

    internal ForcedCrits? Crits { get; set; }

    public IReadOnlyList<StepEvent> Events => _events;

    public bool IsFree =>
        Hero.CurrentCast == null && Hero.CurrentChannel == null && Now >= Hero.GlobalCooldownEndTime;

    public EnemyTarget AddEnemy(double maxHealth = 100_000_000)
    {
        var number = Context.AllEnemies.Count + 1;
        return Context.AddEnemy(100 + number, number, $"Training Mob {number}", maxHealth);
    }

    public T Ability<T>() where T : Ability =>
        Hero.GetAbility<T>() ?? throw new InvalidOperationException($"{Hero.GetType().Name} has no ability {typeof(T).Name}");

    public void Cast<T>(EnemyTarget? target = null) where T : Ability => Cast(Ability<T>(), target);

    public void Cast(Ability ability, EnemyTarget? target = null)
    {
        var attempt = TryCast(ability, target);
        if (!attempt.Succeeded) throw new InvalidOperationException($"Cannot cast {ability.Name} at {Now.TotalSeconds:F3}s: {attempt.Reason}");
    }

    public CastAttempt TryCast<T>(EnemyTarget? target = null) where T : Ability => TryCast(Ability<T>(), target);

    public CastAttempt TryCast(Ability ability, EnemyTarget? target = null)
    {
        var attempt = StartCast(ability, target);
        if (attempt.Succeeded) WaitUntilFree();
        return attempt;
    }

    public CastAttempt StartCast<T>(EnemyTarget? target = null) where T : Ability => StartCast(Ability<T>(), target);

    public CastAttempt StartCast(Ability ability, EnemyTarget? target = null)
    {
        target ??= Enemy;
        Hero.CurrentTarget = target;
        return Context.BeginCast(Hero, ability, target);
    }

    public void Wait(double seconds) => Context.RunUntil(Now + SimTime.FromSeconds(seconds));

    private void WaitUntilFree()
    {
        while (!IsFree)
        {
            var next = Hero.GlobalCooldownEndTime;
            if (Hero.CurrentCast is { } cast && cast.EndTime > next) next = cast.EndTime;
            if (Hero.CurrentChannel is { } channel && channel.Ticks.End > next) next = channel.Ticks.End;
            Context.RunUntil(next > Now ? next : Now + MinStep);
        }
    }

    private void Subscribe()
    {
        void Add(StepEventKind kind, string name, double value = 0, string? target = null, double critChance = 0, bool isCrit = false, int abilityId = 0) =>
            _events.Add(new StepEvent(Now, kind, name, value, target, critChance, isCrit, abilityId));

        Hero.OnCastStarted += (a, _, _) => Add(StepEventKind.CastStarted, a.Name);
        Hero.OnCastCompleted += (a, _, _) => Add(StepEventKind.CastCompleted, a.Name);
        Hero.OnCastCancelled += (a, _, _) => Add(StepEventKind.CastCancelled, a.Name);
        Hero.OnDamageDealt += (in DamageContext hit) => Add(StepEventKind.Damage, hit.AbilityName, hit.Amount, hit.Target?.Name, hit.CritChance, hit.IsCrit, hit.AbilityId);
        Hero.OnResourceGained += (r, amount, _, _) => Add(StepEventKind.ResourceGained, r.Name, amount);
        Hero.OnResourceSpent += (r, amount, _) => Add(StepEventKind.ResourceSpent, r.Name, amount);
        Hero.OnResourceOverflow += (r, amount, _) => Add(StepEventKind.ResourceOverflow, r.Name, amount);
        Hero.Auras.OnGained += (aura, _, _) => Add(StepEventKind.AuraGained, aura.Def.Name, aura.Stacks);
        Hero.Auras.OnRemoved += (aura, _) => Add(StepEventKind.AuraRemoved, aura.Def.Name, aura.Stacks);
    }
}
