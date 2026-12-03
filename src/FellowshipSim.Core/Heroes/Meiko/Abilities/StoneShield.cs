namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class StoneShield : MeikoAbility
{
    public const int DamageEffectId = 1572;
    public const int Hits = 5;

    public const int SoakEffectId = 1571;

    public const int StonesEffectId = 1574;

    public const double SecondaryStatScale = 2.0;

    public static readonly AuraDef Soak = AuraDef.Internal("Stone Shield Soak", 0, 1,
        StatModifier.More(StatType.IncomingDamageMultiplier, Constants.IncomnigDamageMultiplier));

    public static readonly AuraDef Stones = AuraDef.Effect(AbilityName, StonesEffectId, 0, Constants.MaxNumStones,
        modifiers: StatModifier.Increased(StatType.Armor, 1.0 + Constants.ArmorIncrease));

    private readonly double[] _stones = new double[Constants.MaxNumStones];
    private int _count;
    private SimTime _soaksFrom;

    public event Action<SimulationContext>? Activated;

    public List<Func<SimulationContext, double>> LossMultipliers { get; } = [];

    public SimTime NoLossUntil { get; set; }

    public int StoneCount => _count;

    public IReadOnlyList<double> StoneHealth => _stones[.._count];

    public double MaxStoneHealth { get; private set; }

    public StoneShield(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamageAgilityCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        IgnoresGcd = true;
        AoeTargetThreshold = Constants.TargetCountThreshold;
        DamageLogId = LogIds.Effect(DamageEffectId);
        owner.OnDamageTaken += Soaked;
        owner.OnIncomingHit += (_, ctx) => FollowStonesAura(ctx.CurrentTime);
    }

    private void FollowStonesAura(SimTime now)
    {
        int stacks = Owner.Auras.GetStacks(Stones, now);
        if (stacks == _count) return;
        if (MaxStoneHealth <= 0) MaxStoneHealth = StoneHealthAt(now);
        for (int i = _count; i < stacks; i++) _stones[i] = MaxStoneHealth;
        _count = Math.Min(stacks, Constants.MaxNumStones);
        if (_count > 0) Owner.Auras.Apply(Soak, now);
        else Owner.Auras.Remove(Soak, now);
    }

    public double StoneHealthAt(SimTime now) => Constants.AgilityCoefficient * Owner.PrimaryAttribute(now)
        * (1.0 + SecondaryStatScale * (Owner.CritChance(now) + Owner.GetHaste(now) + Owner.Expertise(now) + Owner.SpiritPercent(now)));

    public void Reset()
    {
        _count = 0;
        NoLossUntil = SimTime.Zero;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        MaxStoneHealth = StoneHealthAt(now);
        _count = Constants.MaxNumStones;
        Array.Fill(_stones, MaxStoneHealth);
        _soaksFrom = now + SimTime.FromSeconds(Constants.DamageDuration);
        Owner.Auras.Apply(Soak, now);
        Owner.Auras.Apply(Stones, now, setStacks: _count);
        Activated?.Invoke(ctx);
        PeriodicEffect.Begin(ctx, Name, (Hits - 1) * Constants.DamageTickInterval, Constants.DamageTickInterval, tickOnStart: true, partialFinalTick: false,
            onTick: (c, _) => DealAoeDamage(c, c.ActiveEnemies),
            tickDelaySeconds: PeriodicEffect.ServerFrameSeconds, damageLogId: DamageLogId);
    }

    public void Replenish(double amount, SimTime now)
    {
        if (_count == 0 || amount <= 0) return;
        for (int i = _count - 1; i >= 0 && amount > 0; i--)
        {
            double room = MaxStoneHealth - _stones[i];
            double add = Math.Min(room, amount);
            _stones[i] += add;
            amount -= add;
        }
        if (amount <= 0 || _count >= Constants.MaxNumStones) return;
        _stones[_count++] = Math.Min(amount, MaxStoneHealth);
        Owner.Auras.Apply(Stones, now, setStacks: _count);
    }

    private void Soaked(DamageTaken taken, IncomingHit hit, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        if (_count == 0 || now < _soaksFrom || now < NoLossUntil) return;
        double share = Constants.IncomnigDamageMultiplier;
        double loss = (taken.Amount + taken.Absorbed) / share * (1.0 - share);
        foreach (var multiplier in LossMultipliers) loss *= multiplier(ctx);
        while (loss > 0 && _count > 0)
        {
            ref double stone = ref _stones[_count - 1];
            double used = Math.Min(stone, loss);
            stone -= used;
            loss -= used;
            if (stone > 0) break;
            _count--;
            if (_count > 0) Owner.Auras.Apply(Stones, now, setStacks: _count);
        }
        if (_count > 0) return;
        Owner.Auras.Remove(Stones, now);
        Owner.Auras.Remove(Soak, now);
    }
}
