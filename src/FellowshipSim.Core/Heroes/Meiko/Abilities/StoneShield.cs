namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

/// <summary>
/// Ability 1122: "Summon 3 protective stones around you that spin in a wide circle, dealing 135.2% of Agility physical
/// damage 4 times to all nearby enemies. ... Stone Shield gains Cooldown Acceleration equal to your Haste. Can be used
/// during Global Cooldown". 30 second cooldown, 2 charges. The stones' damage is ability 1121, logged as effect 1572.
/// <para>
/// The stones (game data, <c>GA_Meiko_Passive_DamageSoakBuff_Monitor</c>, ability 1121): a cast puts
/// <see cref="Constants.MaxNumStones"/> full stones up in place of those before. While a stone stands, Meiko has
/// <see cref="Soak"/> (her damage × 0.65) and a stack of <see cref="Stones"/> a stone (+20% Armor each). After each enemy hit
/// the stones lose 0.35 / 0.65 of the health it took from Meiko with its absorbed part, the newest stone first; a stone at 0
/// breaks, and the loss past the last stone is gone. The stones lose nothing for
/// <see cref="Constants.DamageDuration"/> s after the cast, and nothing from a stagger or environment hit. A replay's
/// stones come and go with the engine's hits, as a sim's.
/// </para>
/// </summary>
public partial class StoneShield : MeikoAbility
{
    public const int DamageEffectId = 1572;
    /// <summary>
    /// Combat logs (7Zmfx9gq6HjvThzc fight 2 @ 20.803 and 31.656): each enemy takes 5 hits, 0.04, 0.27, 0.50, 0.77 and 1.00
    /// seconds after the cast, though the tooltip says 4.
    /// </summary>
    public const int Hits = 5;

    /// <summary>Effect 1571: the stones soak the rest of each hit.</summary>
    public const int SoakEffectId = 1571;

    /// <summary>Effect 1574: a stack a stone.</summary>
    public const int StonesEffectId = 1574;

    /// <summary>
    /// The stone health's secondary stat scaler: 1 + 2 × (CritChance + Haste + Expertise + Spirit), the 2 a literal of the
    /// monitor's graph (<c>Get Secondary Attribute Based Scaler</c>, offset 810); the row <c>TotalSecondaryStatModifier</c>
    /// is not read.
    /// </summary>
    public const double SecondaryStatScale = 2.0;

    /// <summary>
    /// Effect 1571: IncomingDamageMultiplier × <see cref="Constants.IncomnigDamageMultiplier"/> (MultiplyCompound), infinite,
    /// on Meiko while a stone stands (row <c>Meiko.DamageSoakBuff.IncomnigDamageMultiplier</c> 0.65, applied at offset 6144
    /// and removed at 4057 of the monitor). No combat log has an event of 1001571, so the aura is the engine's own (log ID 0):
    /// a replay's sync to the log's auras would remove it at each step.
    /// </summary>
    public static readonly AuraDef Soak = AuraDef.Internal("Stone Shield Soak", 0, 1,
        StatModifier.More(StatType.IncomingDamageMultiplier, Constants.IncomnigDamageMultiplier));

    /// <summary>
    /// Effect 1574: Armor Multiplicitive 1 + <see cref="Constants.ArmorIncrease"/> a stack, a stack a stone, at most
    /// <see cref="Constants.MaxNumStones"/> (<c>BPL_Hero_Meiko_Utils:MeikoUtils_AddStone</c> 679 to 791). Combat logs
    /// (7Zmfx9gq6HjvThzc fight 2): 37 applications of 1001574 at 3 stacks, 65 stacks lost one by one. The stacked magnitude
    /// is 1 + 0.2 × stones, added to the other Multiplicitive Armor modifiers (The Oak's): in exact replay Meiko's hits with
    /// the Armor flag read the log's at a median of 1.000 to 1.001 at each Armor state of 0 to 3 stones with The Oak
    /// (2NwV9b6jdhFnzXJk fight 2, BWFTRPJkz24QLjxM fight 2) and at 3 stones without it (DYL3Ph6Fkgp8jVbw fight 1);
    /// 3M2vWr8taxVfTQFY fight 53's states of 1 stone read 1.012 to 1.013
    /// (data/research/tank-healer/tank-armor-terms/Meiko-terms.tsv).
    /// </summary>
    public static readonly AuraDef Stones = AuraDef.Effect(AbilityName, StonesEffectId, 0, Constants.MaxNumStones,
        modifiers: StatModifier.Increased(StatType.Armor, 1.0 + Constants.ArmorIncrease));

    private readonly double[] _stones = new double[Constants.MaxNumStones];
    private int _count;
    private SimTime _soaksFrom;

    /// <summary>Stone Shield was cast (Resonance of Earth).</summary>
    public event Action<SimulationContext>? Activated;

    /// <summary>
    /// Multipliers on the stones' loss of a hit (Harmonic Residual's 0.85 while Twin Souls: Bulwark cools down), read at each
    /// hit.
    /// </summary>
    public List<Func<SimulationContext, double>> LossMultipliers { get; } = [];

    /// <summary>The end of a time with no stone loss (Earthwell's invulnerability after Serenity).</summary>
    public SimTime NoLossUntil { get; set; }

    /// <summary>The stones standing.</summary>
    public int StoneCount => _count;

    /// <summary>The health of each stone standing, the oldest first.</summary>
    public IReadOnlyList<double> StoneHealth => _stones[.._count];

    /// <summary>A stone's max health at the last snapshot.</summary>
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

    /// <summary>
    /// Before a hit, the stones are as many as <see cref="Stones"/>' stacks: a replay sets the aura to the log's stacks at its
    /// steps. A stone the aura adds is full, and the soak is up while a stone stands.
    /// </summary>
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

    /// <summary>
    /// A stone's max health: <see cref="Constants.AgilityCoefficient"/> × Agility × (1 + <see cref="SecondaryStatScale"/> ×
    /// (CritChance + Haste + Expertise + Spirit)), the attributes fractions with the crit base in (monitor 0 to 856 and 6679
    /// to 6725). UNVERIFIED: the graph divides by <c>CasualDamageScaling</c>, taken as 1.
    /// </summary>
    public double StoneHealthAt(SimTime now) => Constants.AgilityCoefficient * Owner.PrimaryAttribute(now)
        * (1.0 + SecondaryStatScale * (Owner.CritChance(now) + Owner.GetHaste(now) + Owner.Expertise(now) + Owner.SpiritPercent(now)));

    /// <summary>A new fight starts with no stone.</summary>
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

    /// <summary>
    /// Health to the stones (Stone Guard): the newest stone first up to its max, the rest down to the older ones; with every
    /// stone full and fewer than <see cref="Constants.MaxNumStones"/>, a new stone of what is left.
    /// </summary>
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

    // After a hit on Meiko, the stones lose 0.35 / 0.65 of what it took with its absorbed part (monitor 5666 to 6054).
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
