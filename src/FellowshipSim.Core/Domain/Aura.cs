using System.Numerics;
using System.Runtime.CompilerServices;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Domain;

public sealed partial record AuraDef(string Name, int LogId, SimTime Duration, int MaxStacks, IReadOnlyList<StatModifier> Modifiers)
{
    internal AuraName AplName { get; private init; } = AuraSlots.NameOfAura(Name);

    internal TallyName TallyName { get; private init; } = TallyName.Of(Name);

    public string Name { get; init { field = value; AplName = AuraSlots.NameOfAura(value); TallyName = TallyName.Of(value); Id = AuraSlots.Of(AplName, value, LogId, SourceId); } } = Name;
    public int LogId { get; init { field = value; Id = AuraSlots.Of(AplName, Name, value, SourceId); } } = LogId;

    public int SourceId { get; init { field = value; Id = AuraSlots.Of(AplName, Name, LogId, value); } }

    public double RefreshCarryoverFraction { get; init; }

    public double ReapplyExtendsSeconds { get; init; }

    public double ExtendedDurationLimitSeconds { get; init; }

    public bool ReapplyKeepsExpiry { get; init; }

    public bool KeepsOnDeath { get; init; }

    public bool ExpiryRemovesOneStack { get; init; }

    public double ExpiryLagSeconds { get; init; } = AuraContainer.ExpiryLagSeconds;

    public bool IsProc { get; init; }

    public bool CrowdControl { get; init; }

    public AuraId Id { get; private init; } = AuraSlots.Of(AuraSlots.NameOfAura(Name), Name, LogId, 0);

    public IReadOnlyList<StatModifier> Modifiers { get; init { field = value; StatMask = MaskOf(value); } } = Modifiers;

    public ulong StatMask { get; private init; } = MaskOf(Modifiers);

    public bool Changes(ulong mask) => (StatMask & mask) != 0;

    public static ulong MaskOf(StatType type) => 1UL << (int)type;

    private static ulong MaskOf(IReadOnlyList<StatModifier> modifiers)
    {
        var mask = 0UL;
        for (var i = 0; i < modifiers.Count; i++) mask |= MaskOf(modifiers[i].Type);
        return mask;
    }

    internal RetunedAura? Retuned { get; init; }

    public static AuraDef Tuned(Func<Tunings, AuraDef> make) => new RetunedAura(make).Compiled;

    internal AuraDef OverAtOnce() => this with { Duration = SimTime.Zero, ExpiryLagSeconds = 0 };

    internal AuraDef Lasting(double seconds)
    {
        var duration = SimTime.FromSeconds(seconds);
        return duration == SimTime.Zero ? OverAtOnce() : duration == Duration ? this : this with { Duration = duration };
    }

    public AuraDef WithDuration(double seconds) => this with { Duration = SimTime.FromSeconds(seconds) };
    public AuraDef WithModifiers(params StatModifier[] modifiers) => this with { Modifiers = modifiers };
    public AuraDef WithMaxStacks(int maxStacks) => this with { MaxStacks = maxStacks };

    public static AuraDef Effect(string name, int effectId, double durationSeconds = 0, int maxStacks = 1, params StatModifier[] modifiers) =>
        new(name, LogIds.Effect(effectId), durationSeconds > 0 ? SimTime.FromSeconds(durationSeconds) : SimTime.Infinite, maxStacks, modifiers);

    public static AuraDef Internal(string name, double durationSeconds, int maxStacks = 1, params StatModifier[] modifiers) =>
        new(name, 0, durationSeconds <= 0 ? SimTime.Infinite : SimTime.FromSeconds(durationSeconds), maxStacks, modifiers);

    public static IEnumerable<AuraDef> DeclaredOn(IEnumerable<Type> types) =>
        types.Distinct().SelectMany(t => Declared.GetValueOrDefault(t) ?? []);
}

public class Aura
{
    public Aura(AuraDef def)
    {
        Def = def;
    }

    public Aura(string name, SimTime duration, params StatModifier[] modifiers)
        : this(new AuraDef(name, 0, duration, 1, modifiers)) { }

    public Aura(string name, SimTime duration, int maxStacks, params StatModifier[] modifiers)
        : this(new AuraDef(name, 0, duration, maxStacks, modifiers)) { }

    public AuraDef Def { get; }
    public string Name => Def.Name;
    public int LogId => Def.LogId;
    public AuraId Id => Def.Id;
    public SimTime Duration => Def.Duration;
    public int MaxStacks => Def.MaxStacks;
    public IReadOnlyList<StatModifier> Modifiers => Def.Modifiers;

    public SimTime AppliedAt { get; internal set; } = SimTime.Zero;
    public SimTime ExpiresAt { get; internal set; } = SimTime.Infinite;
    public int Stacks { get; internal set; } = 1;

    public SimTime GainedAt { get; internal set; }

    public int StacksBeforeGain { get; internal set; }

    public SimTime ExpiresBeforeGain { get; internal set; }

    public bool IsExpired(SimTime now) => now >= ExpiresAt;

    public TargetEffect? Seen(SimTime now, SimTime reaction)
    {
        if (!Def.IsProc || now >= GainedAt + reaction) return TargetEffect.Of(this);
        if (StacksBeforeGain == 0 || ExpiresBeforeGain <= now) return null;
        return new TargetEffect(ExpiresBeforeGain, Math.Min(StacksBeforeGain, Stacks), MaxStacks, Duration);
    }

    public SimTime SeenGainAt(SimTime now, SimTime reaction) =>
        Def.IsProc && now < GainedAt + reaction ? GainedAt + reaction : SimTime.Infinite;
}

public class AuraContainer
{
    private const int FinishedTimersBeforeCompaction = 32;

    private readonly Dictionary<AuraId, Aura> _auras = new();
    private readonly Dictionary<AuraId, long> _uptimeMs = new();
    private readonly Dictionary<AuraId, SimTime> _activeSince = new();

    private static readonly int StatTypes = Enum.GetValues<StatType>().Length;
    private readonly int[] _statVersions = new int[StatTypes];
    private SimTime _nextExpiry = SimTime.Infinite;
    private readonly ModifierFold[] _folds = new ModifierFold[StatTypes];
    private readonly int[] _foldVersions = Enumerable.Repeat(-1, StatTypes).ToArray();
    private readonly double[] _bonuses = new double[StatTypes];
    private readonly int[] _bonusVersions = Enumerable.Repeat(-1, StatTypes).ToArray();

    private SimulationContext? _fight;
    private ScheduledEvent? _expiry;
    private Action<SimulationContext>? _runOut;

    internal void RunOutIn(SimulationContext ctx)
    {
        _fight = ctx;
        _expiry?.Cancel();
        _expiry = null;
        QueueExpiry();
    }

    private void QueueExpiry()
    {
        if (_fight == null || _nextExpiry == SimTime.Infinite) return;
        if (_expiry is { IsPending: true } queued)
        {
            if (queued.Time <= _nextExpiry) return;
            queued.Cancel();
        }
        _expiry = _fight.ScheduleAt(_nextExpiry, _runOut ??= c => CleanExpired(c.CurrentTime), "Aura expiry");
    }

    private readonly List<HastedTimer> _timers = new();

    private int _finishedTimers;
    private int _notifying;

    internal void AddTimer(HastedTimer timer) => _timers.Add(timer);

    internal void ClearTimers()
    {
        _timers.Clear();
        _finishedTimers = 0;
    }

    internal void RemoveTimer(HastedTimer timer)
    {
        if (++_finishedTimers < FinishedTimersBeforeCompaction || _finishedTimers * 2 < _timers.Count || _notifying > 0) return;
        _timers.RemoveAll(t => !t.IsActive);
        _finishedTimers = 0;
    }

    private void NotifyTimers(Aura aura)
    {
        var mods = aura.Modifiers;
        var haste = false;
        for (var i = 0; i < mods.Count && !haste; i++) haste = mods[i].Type is StatType.Haste or StatType.HasteRating;
        if (!haste) return;
        _notifying++;
        try
        {
            var count = _timers.Count;
            for (var i = 0; i < count; i++) _timers[i].Update();
        }
        finally { _notifying--; }
    }

    public event Action<Aura, int, SimTime>? OnGained;

    public event Action<Aura, SimTime>? OnRemoved;

    public event Action<Aura, int, SimTime>? OnStacksLost;

    public IReadOnlyDictionary<AuraId, long> UptimeMs => _uptimeMs;

    public const double ExpiryLagSeconds = 1.0 / 60.0;

    internal Tunings? Tunings { get; set; }

    public Aura Apply(AuraDef def, SimTime now, int stacks = 1, int? setStacks = null)
    {
        if (Tunings is { } tunings) def = tunings.Aura(def);
        CleanExpired(now);
        var expires = def.Duration == SimTime.Infinite ? SimTime.Infinite : now + def.Duration + SimTime.FromSeconds(def.ExpiryLagSeconds);
        if (Find(def) is { } existing)
        {
            var before = existing.Stacks;
            var previousExpiry = existing.ExpiresAt;
            var changedStats = 0UL;
            if (!ReferenceEquals(existing.Def, def) && existing.Def != def)
            {
                changedStats = existing.Def.StatMask | def.StatMask;
                existing = new Aura(def) { AppliedAt = existing.AppliedAt, Stacks = existing.Stacks };
                _auras[def.Id] = existing;
                Place(def.Id, existing);
                Membership++;
            }
            if (def.ReapplyKeepsExpiry && previousExpiry > now)
            {
                expires = previousExpiry;
            }
            else if (def.ReapplyExtendsSeconds > 0 && expires != SimTime.Infinite && previousExpiry > now)
            {
                expires = previousExpiry + SimTime.FromSeconds(def.ReapplyExtendsSeconds);
                if (def.ExtendedDurationLimitSeconds > 0)
                {
                    var limit = existing.AppliedAt + SimTime.FromSeconds(def.ExtendedDurationLimitSeconds + ExpiryLagSeconds);
                    if (expires > limit) expires = limit;
                }
            }
            else if (def.RefreshCarryoverFraction > 0 && expires != SimTime.Infinite && previousExpiry > now)
            {
                var left = (previousExpiry - now).TotalSeconds;
                expires += SimTime.FromSeconds(Math.Min(left, def.Duration.TotalSeconds * def.RefreshCarryoverFraction));
            }
            existing.GainedAt = now;
            existing.StacksBeforeGain = before;
            existing.ExpiresBeforeGain = previousExpiry;
            existing.ExpiresAt = expires;
            existing.Stacks = Math.Clamp(setStacks ?? (existing.Stacks + stacks), 1, existing.MaxStacks);
            if (existing.Stacks != before) changedStats |= existing.Def.StatMask;
            StatsChanged(changedStats);
            ExpiryChanged(expires);
            OnGained?.Invoke(existing, before, now);
            NotifyTimers(existing);
            return existing;
        }

        var aura = new Aura(def)
        {
            AppliedAt = now,
            GainedAt = now,
            ExpiresAt = expires,
            Stacks = Math.Clamp(setStacks ?? stacks, 1, def.MaxStacks)
        };
        _auras[def.Id] = aura;
        Place(def.Id, aura);
        Membership++;
        _activeSince[def.Id] = now;
        StatsChanged(def.StatMask);
        ExpiryChanged(expires);
        OnGained?.Invoke(aura, 0, now);
        NotifyTimers(aura);
        return aura;
    }

    private void StatsChanged(ulong mask)
    {
        for (; mask != 0; mask &= mask - 1) _statVersions[BitOperations.TrailingZeroCount(mask)]++;
    }

    private void ExpiryChanged(SimTime expires)
    {
        if (expires >= _nextExpiry) return;
        _nextExpiry = expires;
        QueueExpiry();
    }

    internal int StatVersion(StatType type) => _statVersions[(int)type];

    internal int Membership { get; private set; }

    public void Apply(Aura aura, SimTime now = default, int? explicitStacks = null) =>
        Apply(aura.Def, now, aura.Stacks, explicitStacks);

    public bool HasAura(AuraDef def, SimTime now = default)
    {
        CleanExpired(now);
        return Find(def) != null;
    }

    public int GetStacks(AuraDef def, SimTime now = default)
    {
        CleanExpired(now);
        return Find(def)?.Stacks ?? 0;
    }

    public void Remove(AuraDef def, SimTime now = default) => Remove(def.Id, now);
    public void ConsumeStack(AuraDef def, SimTime now = default, int count = 1) => ConsumeStack(def.Id, now, count);
    public void Extend(AuraDef def, SimTime duration) => Extend(def.Id, duration);

    public Aura? Get(AuraDef def, SimTime now = default)
    {
        CleanExpired(now);
        return Find(def);
    }

    private Aura?[] _bySlot = [];

    private Aura? Find(AuraDef def) => Find(def.Id);

    private Aura? Find(AuraId id)
    {
        var slot = id.Slot;
        return slot < _bySlot.Length ? _bySlot[slot] : null;
    }

    private void Place(AuraId id, Aura? aura)
    {
        var slot = id.Slot;
        if (slot >= _bySlot.Length)
        {
            if (aura == null) return;
            Array.Resize(ref _bySlot, Math.Max(slot + 1, AuraSlots.Count));
        }
        _bySlot[slot] = aura;
    }

    public Aura? Get(AuraId id, SimTime now = default)
    {
        CleanExpired(now);
        return Find(id);
    }

    public void Extend(AuraId id, SimTime duration)
    {
        if (Find(id) is { } aura && aura.ExpiresAt != SimTime.Infinite)
        {
            aura.ExpiresAt += duration;
            ExpiryChanged(aura.ExpiresAt);
        }
    }

    public void ConsumeStack(AuraId id, SimTime now = default, int count = 1)
    {
        CleanExpired(now);
        if (Find(id) is { } aura)
        {
            if (aura.Stacks > count)
            {
                var before = aura.Stacks;
                aura.Stacks -= count;
                StatsChanged(aura.Def.StatMask);
                OnStacksLost?.Invoke(aura, before, now);
            }
            else Remove(id, now);
        }
    }

    public void Remove(AuraId id, SimTime now = default)
    {
        if (_auras.Remove(id, out var aura))
        {
            Place(id, null);
            Membership++;
            StatsChanged(aura.Def.StatMask);
            if (_activeSince.Remove(id, out var start))
            {
                var endTime = aura.ExpiresAt != SimTime.Infinite && aura.ExpiresAt < now ? aura.ExpiresAt : now;
                var duration = Math.Max(0, (endTime - start).Milliseconds);
                _uptimeMs[id] = _uptimeMs.GetValueOrDefault(id, 0L) + duration;
            }
            OnRemoved?.Invoke(aura, now);
            NotifyTimers(aura);
        }
    }

    public bool HasAura(AuraId id, SimTime now = default)
    {
        CleanExpired(now);
        return Find(id) != null;
    }

    public int GetStacks(AuraId id, SimTime now = default)
    {
        CleanExpired(now);
        return Find(id)?.Stacks ?? 0;
    }

    public Dictionary<AuraId, Aura>.ValueCollection Active(SimTime now = default)
    {
        CleanExpired(now);
        return _auras.Values;
    }

    public Aura? FindActive(AuraName name, SimTime now)
    {
        CleanExpired(now);
        Aura? found = null;
        foreach (var id in name.Ids)
        {
            if (Find(id) is not { } aura || !name.Names(aura)) continue;
            if (found != null) return FirstActive(name);
            found = aura;
        }
        return found;
    }

    private Aura? FirstActive(AuraName name)
    {
        foreach (var aura in _auras.Values)
        {
            if (name.Names(aura)) return aura;
        }
        return null;
    }

    public Dictionary<AuraId, int> GetActiveAuraStacks(SimTime now = default)
    {
        CleanExpired(now);
        return _auras.ToDictionary(pair => pair.Key, pair => pair.Value.Stacks);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void CleanExpired(SimTime now)
    {
        if (now == default || now < _nextExpiry) return;
        RunOut(now);
    }

    private void RunOut(SimTime now)
    {
        var expired = _expired ?? new List<Aura>();
        _expired = null;
        var next = SimTime.Infinite;
        foreach (var aura in _auras.Values)
        {
            if (aura.IsExpired(now))
            {
                expired.Add(aura);
            }
            else if (aura.ExpiresAt < next)
            {
                next = aura.ExpiresAt;
            }
        }
        _nextExpiry = next;
        QueueExpiry();
        foreach (var aura in expired)
        {
            if (aura.Def.ExpiryRemovesOneStack && aura.Stacks > 1) LoseStackOnExpiry(aura);
            else Remove(aura.Id, aura.ExpiresAt);
        }
        expired.Clear();
        _expired = expired;
    }

    private void LoseStackOnExpiry(Aura aura)
    {
        var at = aura.ExpiresAt;
        var before = aura.Stacks;
        aura.Stacks--;
        aura.ExpiresAt = at + aura.Duration + SimTime.FromSeconds(aura.Def.ExpiryLagSeconds);
        StatsChanged(aura.Def.StatMask);
        ExpiryChanged(aura.ExpiresAt);
        OnGained?.Invoke(aura, before, at);
        NotifyTimers(aura);
    }

    private List<Aura>? _expired;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Fold(StatType type, double baseValue, SimTime now = default) => FoldOf(type, now).Apply(baseValue);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ModifierFold FoldOf(StatType type, SimTime now = default)
    {
        CleanExpired(now);
        var statIndex = (int)type;
        if (_foldVersions[statIndex] != _statVersions[statIndex]) Refold(type);
        return _folds[statIndex];
    }

    private void Refold(StatType type)
    {
        var statIndex = (int)type;
        var stat = AuraDef.MaskOf(type);
        var fold = new ModifierFold();
        foreach (var aura in _auras.Values)
        {
            if (!aura.Def.Changes(stat)) continue;
            var mods = aura.Modifiers;
            for (var i = 0; i < mods.Count; i++)
            {
                if (mods[i].Type == type) fold.Accept(mods[i], aura.Stacks);
            }
        }
        _folds[statIndex] = fold;
        _foldVersions[statIndex] = _statVersions[statIndex];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double SumBonuses(StatType type, SimTime now = default)
    {
        CleanExpired(now);
        var statIndex = (int)type;
        if (_bonusVersions[statIndex] != _statVersions[statIndex]) Resum(type);
        return _bonuses[statIndex];
    }

    private void Resum(StatType type)
    {
        var statIndex = (int)type;
        var stat = AuraDef.MaskOf(type);
        var sum = 0.0;
        foreach (var aura in _auras.Values)
        {
            if (!aura.Def.Changes(stat)) continue;
            var mods = aura.Modifiers;
            for (var i = 0; i < mods.Count; i++)
            {
                if (mods[i].Type == type) sum += mods[i].Value - 1.0;
            }
        }
        _bonuses[statIndex] = sum;
        _bonusVersions[statIndex] = _statVersions[statIndex];
    }

    public double GetTotalModifier(StatType type, SimTime now = default) => Fold(type, 0.0, now);

    public void ClearAll()
    {
        _auras.Clear();
        Array.Clear(_bySlot);
        Membership++;
        _activeSince.Clear();
        for (var t = 0; t < StatTypes; t++) _statVersions[t]++;
        _nextExpiry = SimTime.Infinite;
        _expiry?.Cancel();
        _expiry = null;
    }

    public void FinalizeUptimes(SimTime combatEndTime)
    {
        foreach (var (id, start) in _activeSince)
        {
            var duration = Math.Max(0, (combatEndTime - start).Milliseconds);
            _uptimeMs[id] = _uptimeMs.GetValueOrDefault(id, 0L) + duration;
        }
        _activeSince.Clear();
    }

    public double GetUptimePercent(AuraId id, SimTime totalCombatDuration)
    {
        if (totalCombatDuration.Milliseconds <= 0) return 0.0;
        return (double)_uptimeMs.GetValueOrDefault(id, 0L) / totalCombatDuration.Milliseconds * Percentage.PerFraction;
    }
}
