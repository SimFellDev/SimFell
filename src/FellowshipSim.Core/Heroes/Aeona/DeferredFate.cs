namespace FellowshipSim.Core.Heroes.Aeona;

/// <summary>
/// Aura of Deferred Fate (ability 1963, effect 2739 on every member): "30% of a member's damage taken is Staggered over 15
/// seconds." A hit's staggered part comes off its health amount after the absorbs (<see cref="PartyMember.HitReductions"/>,
/// counted as absorbed) and goes into the member's Stagger. The Stagger deals it back in the ticks of effect 2696 "Stagger" every
/// <see cref="TickSeconds"/>: each part over the next tick, in the share of a period left to it, and the
/// <see cref="Buckets"/> − 1 ticks after it. A tick is no enemy hit: the member's absorbs take their part of it, and its
/// health loses the rest. The Stagger holds <see cref="MaxHealthShare"/> of the member's max health at most: the whole share comes
/// off each hit, and the part past the cap never ticks. A member's death empties its Stagger. Game data: the share is <c>GE_Lisa_Stagger_Attributes</c> row
/// <c>Lisa.Stagger.DamageStaggerAdditionFactor</c>; the period, the buckets and the cap are <c>CRStaggerActorComponent</c>
/// on <c>BP_PlayerCharacter</c> (rows <c>Stagger.Period</c>, <c>Stagger.AmountOfBuckets</c>, <c>Stagger.MaxHealthPercentage</c>);
/// the tick effect <c>GE_Shared_Stagger_Damage</c> has preset Empty (no armor, multiplier, crit or spread) and
/// <c>EffectLogic.DamageIgnoreStagger</c>. Combat logs (PFtrX9RZJxmv1QfT fight 2, WcTBrQNX46m9axqP fight 12, every member):
/// each staggered part is 0.300 of the hit's logged amount and that part (median of 1,521 and 967 hits); the ticks are 3.005 s
/// apart (median); a part of 3771 at 181.985 s ticks 10 at 182.018 s, then 940 four times; one of 6689 at 195.440 s ticks
/// 777 at 197.041 s, then 1478 four times (WcTBrQNX46m9axqP fight 12, player 66). Combat logs (PFtrX9RZJxmv1QfT fight 2, player 22; WcTBrQNX46m9axqP
/// fight 12, player 68): the staggered part stays 0.300 of the hit with the pool past 18,368 (60% of 30,614) at 112.483 s,
/// whose ticks of 3,311 and 2,816 are a fifth of a capped pool; after the death at 139.176 s the ticks of a pool of 16,794 are
/// 0 until the next hit. UNVERIFIED: the tick clock's phase (the fight's start here), and the order of a cleanse over the parts (each in
/// proportion here).
/// </summary>
public sealed class DeferredFate
{
    public const int AuraEffectId = 2739;
    public const int StaggerEffectId = 2696;

    /// <summary>Game data: row <c>Lisa.Stagger.DamageStaggerAdditionFactor</c> of effect 2739, 0.3.</summary>
    public const double StaggerShare = 0.3;

    /// <summary>Game data: <c>CRStaggerActorComponent.StaggerPeriodRef</c>, row <c>Stagger.Period</c>.</summary>
    public const double TickSeconds = 3.0;

    /// <summary>Game data: <c>CRStaggerActorComponent.StaggerDurationRef</c>, row <c>Stagger.AmountOfBuckets</c>.</summary>
    public const int Buckets = 5;

    /// <summary>Game data: <c>CRStaggerActorComponent.StaggerMaxHealthPercentage</c>, row <c>Stagger.MaxHealthPercentage</c>.</summary>
    public const double MaxHealthShare = 0.6;

    public static int StaggerLogId => LogIds.Effect(StaggerEffectId);

    /// <summary>The aura on every member while Aeona's aura holds it (all fight in a sim).</summary>
    public static readonly AuraDef Aura = AuraDef.Effect("Aura of Deferred Fate", AuraEffectId);

    /// <summary>The share of a hit a member staggers now: <see cref="StaggerShare"/>, or what <see cref="ShareOverride"/> gives.</summary>
    public Func<PartyMember, SimTime, double?> ShareOverride { get; set; } = (_, _) => null;

    /// <summary>A part of a hit went into a member's Stagger.</summary>
    public event Action<SimulationContext, PartyMember, double>? Staggered;

    /// <summary>A Stagger tick on a member: its amount, before the absorbs.</summary>
    public event Action<SimulationContext, PartyMember, double>? Ticked;

    private sealed class Part
    {
        public double PerTick;
        public double FirstTick;
        public int TicksLeft;
    }

    private sealed class Pool
    {
        public readonly List<Part> Parts = new();
        public bool Ticking;
    }

    private readonly Dictionary<PartyMember, Pool> _pools = new();
    private SimulationContext? _fight;
    private SimTime _clockStart;

    /// <summary>Binds the aura on every member of the fight.</summary>
    public void Begin(SimulationContext ctx)
    {
        _fight = ctx;
        _pools.Clear();
        _clockStart = ctx.CurrentTime;
        foreach (var member in ctx.Party)
        {
            _pools[member] = new Pool();
            member.Actor.Auras.Apply(Aura, ctx.CurrentTime);
            if (!_bound.Add(member)) continue;
            member.HitReductions += (m, amount, c) => c == _fight ? Stagger(c, m, amount) : 0.0;
            member.Died += (m, c) =>
            {
                if (c == _fight && _pools.TryGetValue(m, out var held)) held.Parts.Clear();
            };
        }
    }

    // The members whose hits the aura already reads: a fight that begins again binds none twice.
    private readonly HashSet<PartyMember> _bound = new(ReferenceEqualityComparer.Instance);

    public void Reset() => _pools.Clear();

    /// <summary>The Stagger a member holds now.</summary>
    public double StaggerOf(PartyMember member) => _pools.TryGetValue(member, out var pool) ? Held(pool) : 0.0;

    private static double Held(Pool pool)
    {
        double sum = 0;
        foreach (var p in pool.Parts) sum += p.FirstTick + p.PerTick * (p.TicksLeft - 1);
        return sum;
    }

    private double Stagger(SimulationContext ctx, PartyMember member, double amount)
    {
        if (amount <= 0 || !_pools.TryGetValue(member, out var pool)) return 0.0;
        double share = ShareOverride(member, ctx.CurrentTime) ?? StaggerShare;
        // The whole share comes off the hit; the Stagger keeps what fits under its cap.
        double part = amount * share;
        Add(ctx, member, pool, Math.Min(part, Math.Max(0.0, MaxHealthShare * member.Health.Max - Held(pool))));
        Staggered?.Invoke(ctx, member, part);
        return part;
    }

    /// <summary>Adds <paramref name="amount"/> to a member's Stagger directly (Flash Revision's share of its heal).</summary>
    public void Add(SimulationContext ctx, PartyMember member, double amount)
    {
        if (amount <= 0 || !_pools.TryGetValue(member, out var pool)) return;
        Add(ctx, member, pool, Math.Min(amount, Math.Max(0.0, MaxHealthShare * member.Health.Max - Held(pool))));
    }

    private void Add(SimulationContext ctx, PartyMember member, Pool pool, double amount)
    {
        if (amount <= 0) return;
        var now = ctx.CurrentTime;
        double elapsed = (now - _clockStart).TotalSeconds;
        double next = _clockStart.TotalSeconds + (Math.Floor(elapsed / TickSeconds) + 1) * TickSeconds;
        double fraction = Math.Clamp((next - now.TotalSeconds) / TickSeconds, 0.0, 1.0);
        double perTick = amount / (Buckets - 1 + fraction);
        pool.Parts.Add(new Part { PerTick = perTick, FirstTick = perTick * fraction, TicksLeft = Buckets });
        if (pool.Ticking) return;
        pool.Ticking = true;
        ctx.ScheduleAt(SimTime.FromSeconds(next), c => Tick(c, member, pool), "Stagger");
    }

    private void Tick(SimulationContext ctx, PartyMember member, Pool pool)
    {
        if (ctx != _fight) return;
        // A member's death empties its Stagger.
        if (member.Health.IsDead)
        {
            pool.Parts.Clear();
            pool.Ticking = false;
            return;
        }
        double amount = 0;
        for (int i = pool.Parts.Count - 1; i >= 0; i--)
        {
            var p = pool.Parts[i];
            amount += p.FirstTick;
            p.FirstTick = p.PerTick;
            if (--p.TicksLeft <= 0) pool.Parts.RemoveAt(i);
        }
        if (amount > 0)
        {
            Ticked?.Invoke(ctx, member, amount);
            double absorbed = member.TakeByAbsorbs(amount, ctx);
            member.Health.Lose(Math.Max(0.0, amount - absorbed), ctx);
        }
        if (pool.Parts.Count == 0)
        {
            pool.Ticking = false;
            return;
        }
        ctx.Schedule(SimTime.FromSeconds(TickSeconds), c => Tick(c, member, pool), "Stagger");
    }

    /// <summary>
    /// Takes up to <paramref name="amount"/> off a member's Stagger, each part in proportion; returns the amount taken
    /// (Amend Fate, Restore Continuity, Echoes of Divinity).
    /// </summary>
    public double Cleanse(PartyMember member, double amount)
    {
        if (amount <= 0 || !_pools.TryGetValue(member, out var pool)) return 0.0;
        double held = Held(pool);
        if (held <= 0) return 0.0;
        double taken = Math.Min(amount, held);
        double keep = (held - taken) / held;
        foreach (var p in pool.Parts)
        {
            p.FirstTick *= keep;
            p.PerTick *= keep;
        }
        if (keep <= 0) pool.Parts.Clear();
        return taken;
    }
}
