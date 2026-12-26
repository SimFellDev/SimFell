using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Aeona;

public sealed partial class DeferredFate(Aeona owner)
{
    public const int AuraEffectId = 2739;
    public const int StaggerEffectId = 2696;

    public const double StaggerShare = 0.3;

    public const double TickSeconds = 3.0;

    public const int Buckets = 5;

    public const double MaxHealthShare = 0.6;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned { get; } = owner.Tunings.Of<Tuning>();

    public static int StaggerLogId => LogIds.Effect(StaggerEffectId);

    public static readonly AuraDef Aura = AuraDef.Effect("Aura of Deferred Fate", AuraEffectId);

    private static readonly DeathCause StaggerCause = new(TallyName.Of(Aura.Name), StaggerLogId);

    public Func<PartyMember, SimTime, double?> ShareOverride { get; set; } = (_, _) => null;

    public event Action<SimulationContext, PartyMember, double>? Staggered;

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

    public void Begin(SimulationContext ctx)
    {
        if (!ReferenceEquals(_fight, ctx)) _bound.Clear();
        _fight = ctx;
        _pools.Clear();
        _clockStart = ctx.CurrentTime;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Tuned.TickSeconds);
        if (Tuned.Buckets <= 0) return;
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

    private readonly HashSet<PartyMember> _bound = new(ReferenceEqualityComparer.Instance);

    public void Reset() => _pools.Clear();

    public double StaggerOf(PartyMember member) => _pools.TryGetValue(member, out var pool) ? Held(pool) : 0.0;

    private static double Held(Pool pool)
    {
        var sum = 0.0;
        foreach (var part in pool.Parts) sum += part.FirstTick + part.PerTick * (part.TicksLeft - 1);
        return sum;
    }

    private double Stagger(SimulationContext ctx, PartyMember member, double amount)
    {
        if (amount <= 0 || !_pools.TryGetValue(member, out var pool)) return 0.0;
        var share = ShareOverride(member, ctx.CurrentTime) ?? Tuned.StaggerShare;
        var part = amount * share;
        Add(ctx, member, pool, Math.Min(part, Math.Max(0.0, Tuned.MaxHealthShare * member.Health.Max - Held(pool))));
        Staggered?.Invoke(ctx, member, part);
        member.AddStaggered(part);
        return part;
    }

    public void Add(SimulationContext ctx, PartyMember member, double amount)
    {
        if (amount <= 0 || !_pools.TryGetValue(member, out var pool)) return;
        Add(ctx, member, pool, Math.Min(amount, Math.Max(0.0, Tuned.MaxHealthShare * member.Health.Max - Held(pool))));
    }

    private void Add(SimulationContext ctx, PartyMember member, Pool pool, double amount)
    {
        if (amount <= 0) return;
        var now = ctx.CurrentTime;
        var elapsed = (now - _clockStart).TotalSeconds;
        var next = _clockStart.TotalSeconds + (Math.Floor(elapsed / Tuned.TickSeconds) + 1) * Tuned.TickSeconds;
        var fraction = Math.Clamp((next - now.TotalSeconds) / Tuned.TickSeconds, 0.0, 1.0);
        var perTick = amount / (Tuned.Buckets - 1 + fraction);
        pool.Parts.Add(new Part { PerTick = perTick, FirstTick = perTick * fraction, TicksLeft = Tuned.Buckets });
        if (pool.Ticking) return;
        pool.Ticking = true;
        ctx.ScheduleAt(SimTime.FromSeconds(next), c => Tick(c, member, pool), "Stagger");
    }

    private void Tick(SimulationContext ctx, PartyMember member, Pool pool)
    {
        if (ctx != _fight) return;
        if (member.Health.IsDead)
        {
            pool.Parts.Clear();
            pool.Ticking = false;
            return;
        }
        var amount = 0.0;
        for (var i = pool.Parts.Count - 1; i >= 0; i--)
        {
            var part = pool.Parts[i];
            amount += part.FirstTick;
            part.FirstTick = part.PerTick;
            if (--part.TicksLeft <= 0) pool.Parts.RemoveAt(i);
        }
        if (amount > 0)
        {
            Ticked?.Invoke(ctx, member, amount);
            member.TakeSelfDamage(amount, StaggerCause, ctx);
        }
        if (pool.Parts.Count == 0)
        {
            pool.Ticking = false;
            return;
        }
        ctx.Schedule(SimTime.FromSeconds(Tuned.TickSeconds), c => Tick(c, member, pool), "Stagger");
    }

    public double Cleanse(PartyMember member, double amount)
    {
        if (amount <= 0 || !_pools.TryGetValue(member, out var pool)) return 0.0;
        var held = Held(pool);
        if (held <= 0) return 0.0;
        var taken = Math.Min(amount, held);
        var keep = (held - taken) / held;
        foreach (var part in pool.Parts)
        {
            part.FirstTick *= keep;
            part.PerTick *= keep;
        }
        if (keep <= 0) pool.Parts.Clear();
        return taken;
    }
}
