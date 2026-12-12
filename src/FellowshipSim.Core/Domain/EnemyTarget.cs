using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Domain;

public class EnemyTarget : Actor
{
    public const double DefaultHealth = 1_000_000;

    private const double LeastHealthSeconds = 0.001;

    public double MaxHealth { get; set; } = DefaultHealth;

    public double CurrentHealth
    {
        get => _clock == null ? field
            : MaxHealth * Math.Clamp(1.0 - (_clock.CurrentTime.TotalSeconds - _healthStart) / _healthSeconds, 0.0, 1.0);
        set;
    } = DefaultHealth;

    private SimulationContext? _clock;
    private double _healthStart, _healthSeconds;
    private SimTime _diesAt = SimTime.Infinite;

    public SimTime DiesAt => _diesAt;

    public double HeroDamage { get; internal set; }

    public bool HasDied { get; internal set; }

    public bool IsBoss { get; set; }

    public double CritChance { get; set; } = DamageTakenFormula.EnemyCritChance;

    public double CritMultiplier { get; set; } = DamageTakenFormula.EnemyCritMultiplier;

    public bool IsPriority { get; set; }

    public bool IsTrainingDummy { get; set; }

    internal object? EffectTracker { get; set; }

    internal object? TrackedEffects { get; set; }

    public void FollowTime(SimulationContext ctx, SimTime start, SimTime end)
    {
        _clock = ctx;
        _healthStart = start.TotalSeconds;
        _healthSeconds = Math.Max(LeastHealthSeconds, (end - start).TotalSeconds);
        _diesAt = end;
    }

    public bool HealthFollowsTime => _clock != null;

    public double HealthPercent => HealthFraction * Percentage.PerFraction;
    public double HealthFraction => MaxHealth > 0 ? CurrentHealth / MaxHealth : 0.0;

    public double SpiritPointValue { get; set; }

    public double SpiritHealthFraction { get; set; } = 1.0;

    public void HealedTo(double healthFraction) => SpiritHealthFraction = Math.Max(SpiritHealthFraction, healthFraction);

    public string? CastAbility { get; private set; }

    public SimTime CastStart { get; private set; }

    public SimTime CastEnd { get; private set; }

    public bool IsCasting => CastAbility != null;

    public DifficultyLevel? Difficulty { get; set; }

    public double DamageScale(SimTime now) => Auras.Fold(StatType.DamageScale, 1.0, now);

    private ScheduledEvent? _nextCast, _castEnd;

    public void CastOnCooldown(SimulationContext ctx, EnemyCast cast)
    {
        var cooldown = SimTime.FromSeconds(cast.CooldownSeconds);
        void Begin(SimulationContext context)
        {
            CastAbility = cast.Ability;
            CastStart = context.CurrentTime;
            CastEnd = context.CurrentTime + SimTime.FromSeconds(cast.CastSeconds);
            _castEnd = context.ScheduleAt(CastEnd, _ => StopCast(), cast.Ability);
            _nextCast = context.Schedule(cooldown, Begin, cast.Ability);
        }
        _nextCast = ctx.Schedule(cooldown, Begin, cast.Ability);
    }

    public void BeginCast(SimulationContext ctx, string ability, double seconds, Action<SimulationContext>? completed = null)
    {
        StopCast();
        CastAbility = ability;
        CastStart = ctx.CurrentTime;
        CastEnd = ctx.CurrentTime + SimTime.FromSeconds(seconds);
        CastChanged?.Invoke(ctx, this);
        _castEnd = ctx.ScheduleAt(CastEnd, c =>
        {
            _castEnd = null;
            CastAbility = null;
            CastChanged?.Invoke(c, this);
            completed?.Invoke(c);
        }, ability);
    }

    public event Action<SimulationContext, EnemyTarget>? CastChanged;

    public event Action<SimulationContext, EnemyTarget>? Interrupted;

    public bool StopCastByParty(SimulationContext ctx)
    {
        if (!StopCast()) return false;
        CastChanged?.Invoke(ctx, this);
        return true;
    }

    internal void RaiseInterrupted(SimulationContext ctx)
    {
        CastChanged?.Invoke(ctx, this);
        Interrupted?.Invoke(ctx, this);
    }

    internal bool StopCast()
    {
        if (CastAbility == null) return false;
        _castEnd?.Cancel();
        _castEnd = null;
        CastAbility = null;
        return true;
    }

    public override void Arise(SimulationContext ctx)
    {
        HeroDamage = 0;
        SpiritHealthFraction = 1.0;
        HasDied = false;
        base.Arise(ctx);
    }

    public override void Demise(SimulationContext ctx)
    {
        StopCast();
        _nextCast?.Cancel();
        _nextCast = null;
        base.Demise(ctx);
    }

    public EnemyTarget(int id, int instanceId = 1, string name = "Enemy")
    {
        Id = id;
        InstanceId = instanceId;
        Name = name;
    }
}
