namespace FellowshipSim.Core.Engine;

public sealed class PendingHit
{
    private static readonly TallyName NoName = TallyName.Of(string.Empty);

    internal PendingHit() { }

    public Hero Source { get; private set; } = null!;
    public EnemyTarget? Target { get; private set; }
    public int AbilityId { get; private set; }
    public TallyName TallyName { get; private set; } = NoName;
    public string AbilityName => TallyName.Name;
    public bool CanCrit { get; private set; }
    public bool? ForcedCrit { get; private set; }
    public bool Snapshot { get; private set; }

    public Ability? Ability { get; private set; }
    public TallyName? Group { get; internal set; }
    public double DamageMultiplier { get; private set; }
    public double CastCritChance { get; private set; }
    public double ExtraCritChance { get; private set; }

    private SimulationContext.HitNumbers _fixed;
    private bool _kept;
    private Func<SimulationContext, SimulationContext.HitNumbers>? _compute;

    internal Action<SimulationContext, double>? OnLanded { get; private set; }
    internal double TickFraction { get; set; }
    internal HitRequest Released { get; set; }
    internal HitOutcome Outcome { get; set; }
    internal HastedTimer? Tick { get; set; }

    internal void Begin(Hero source, EnemyTarget? target, int abilityId, TallyName abilityName, bool canCrit, bool? forcedCrit,
        Action<SimulationContext, double>? onLanded, bool snapshot)
    {
        Source = source;
        Target = target;
        AbilityId = abilityId;
        TallyName = abilityName;
        CanCrit = canCrit;
        ForcedCrit = forcedCrit;
        OnLanded = onLanded;
        Snapshot = snapshot;
    }

    internal void FromAbility(Ability ability, double damageMultiplier, double castCritChance, double extraCritChance)
    {
        Ability = ability;
        DamageMultiplier = damageMultiplier;
        CastCritChance = castCritChance;
        ExtraCritChance = extraCritChance;
    }

    internal void FromNumbers(SimulationContext.HitNumbers numbers) => _fixed = numbers;

    internal void KeepNumbers(SimulationContext.HitNumbers numbers)
    {
        _fixed = numbers;
        _kept = true;
    }

    internal void FromCompute(Func<SimulationContext, SimulationContext.HitNumbers> compute) => _compute = compute;

    public SimulationContext.HitNumbers Compute(SimulationContext ctx)
    {
        if (_kept) return _fixed;
        if (Ability is { } ability) return ability.NumbersNow(ctx, Target, DamageMultiplier, ExtraCritChance + CastCritChance);
        return _compute != null ? _compute(ctx) : _fixed;
    }

    internal void Clear()
    {
        Source = null!;
        Target = null;
        TallyName = NoName;
        OnLanded = null;
        Ability = null;
        Group = null;
        _compute = null;
        _fixed = default;
        _kept = false;
        Released = default;
        Outcome = default;
        Tick = null;
    }
}
