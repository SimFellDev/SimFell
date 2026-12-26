namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class StoneShield : MeikoAbility
{
    public const int DamageEffectId = 1572;
    public const int Hits = 5;

    public const int SoakEffectId = 1571;

    public const int StonesEffectId = 1574;

    public const double SecondaryStatScale = 2.0;

    public static readonly AuraDef Soak = AuraDef.Tuned(t => AuraDef.Internal("Stone Shield Soak", 0, 1,
        StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomnigDamageMultiplier)));

    public static readonly AuraDef Stones = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, StonesEffectId, 0, t.Of<Tuning>().MaxNumStones,
        modifiers: StatModifier.Increased(StatType.Armor, 1.0 + t.Of<Tuning>().ArmorIncrease)));

    private readonly double[] _stones;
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
        var tuned = Tunings.Of<Tuning>();
        _stones = new double[tuned.MaxNumStones];
        BaseCoefficient = tuned.DamageAgilityCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        IgnoresGcd = true;
        AoeTargetThreshold = tuned.TargetCountThreshold;
        DamageLogId = LogIds.Effect(DamageEffectId);
        owner.OnDamageTaken += Soaked;
        owner.OnIncomingHit += (_, ctx) => FollowStonesAura(ctx.CurrentTime);
        owner.OnSpiritRefund += (_, _, ctx) => AddStone(ctx.CurrentTime);
    }

    public void AddStone(SimTime now)
    {
        if (_count >= Tuned.MaxNumStones) return;
        if (MaxStoneHealth <= 0) MaxStoneHealth = StoneHealthAt(now);
        _stones[_count++] = MaxStoneHealth;
        Owner.Auras.Apply(Soak, now);
        Owner.Auras.Apply(Stones, now, setStacks: _count);
    }

    private void FollowStonesAura(SimTime now)
    {
        var stacks = Owner.Auras.GetStacks(Stones, now);
        if (stacks == _count) return;
        if (MaxStoneHealth <= 0) MaxStoneHealth = StoneHealthAt(now);
        for (var i = _count; i < stacks; i++) _stones[i] = MaxStoneHealth;
        _count = Math.Min(stacks, Tuned.MaxNumStones);
        if (_count > 0) Owner.Auras.Apply(Soak, now);
        else Owner.Auras.Remove(Soak, now);
    }

    public double StoneHealthAt(SimTime now) => Tuned.AgilityCoefficient * Owner.PrimaryAttribute(now)
        * (1.0 + Tuned.SecondaryStatScale * (Owner.CritChance(now) + Owner.GetHaste(now) + Owner.Expertise(now) + Owner.SpiritPercent(now)));

    public void Reset()
    {
        _count = 0;
        MaxStoneHealth = 0;
        NoLossUntil = SimTime.Zero;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        MaxStoneHealth = StoneHealthAt(now);
        _count = Tuned.MaxNumStones;
        Array.Fill(_stones, MaxStoneHealth);
        _soaksFrom = now + SimTime.FromSeconds(Tuned.DamageDuration);
        Owner.Auras.Apply(Soak, now);
        Owner.Auras.Apply(Stones, now, setStacks: _count);
        Activated?.Invoke(ctx);
        PeriodicEffect.Begin(ctx, Name, (Tuned.Hits - 1) * Tuned.DamageTickInterval, Tuned.DamageTickInterval, tickOnStart: true, partialFinalTick: false,
            onTick: (c, _) => DealAoeDamage(c, c.ActiveEnemies),
            tickDelaySeconds: PeriodicEffect.ServerFrameSeconds, damageLogId: DamageLogId);
    }

    public void Replenish(double amount, SimTime now)
    {
        if (_count == 0 || amount <= 0) return;
        for (var i = _count - 1; i >= 0 && amount > 0; i--)
        {
            var room = MaxStoneHealth - _stones[i];
            var add = Math.Min(room, amount);
            _stones[i] += add;
            amount -= add;
        }
        if (amount <= 0 || _count >= Tuned.MaxNumStones) return;
        _stones[_count++] = Math.Min(amount, MaxStoneHealth);
        Owner.Auras.Apply(Stones, now, setStacks: _count);
    }

    private void Soaked(DamageTaken taken, IncomingHit hit, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        if (_count == 0 || now < _soaksFrom || now < NoLossUntil) return;
        var share = Tuned.IncomnigDamageMultiplier;
        var loss = (taken.Amount + taken.Absorbed) / share * (1.0 - share);
        foreach (var multiplier in LossMultipliers) loss *= multiplier(ctx);
        while (loss > 0 && _count > 0)
        {
            ref var stone = ref _stones[_count - 1];
            var used = Math.Min(stone, loss);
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
