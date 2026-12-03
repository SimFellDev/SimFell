using System.Numerics;
using System.Runtime.CompilerServices;

namespace FellowshipSim.Core.Domain;

public sealed partial record AuraDef(string Name, int LogId, SimTime Duration, int MaxStacks, IReadOnlyList<StatModifier> Modifiers)
{
    public string Name { get; init { field = value; Key = KeyOf(value, LogId, SourceId); } } = Name;
    public int LogId { get; init { field = value; Key = KeyOf(Name, value, SourceId); } } = LogId;

    public int SourceId { get; init { field = value; Key = KeyOf(Name, LogId, value); } }

    public double RefreshCarryoverFraction { get; init; }

    public double ReapplyExtendsSeconds { get; init; }

    public double ExtendedDurationLimitSeconds { get; init; }

    public bool ReapplyKeepsExpiry { get; init; }

    public bool KeepsOnDeath { get; init; }

    public bool ExpiryRemovesOneStack { get; init; }

    public bool IsProc { get; init; }

    public string Key { get; private init { field = value; Slot = AuraSlots.Of(value); } } = KeyOf(Name, LogId, 0);

    internal int Slot { get; private init; } = AuraSlots.Of(KeyOf(Name, LogId, 0));

    public IReadOnlyList<StatModifier> Modifiers { get; init { field = value; StatMask = MaskOf(value); } } = Modifiers;

    public ulong StatMask { get; private init; } = MaskOf(Modifiers);

    public bool Changes(ulong mask) => (StatMask & mask) != 0;

    public static ulong MaskOf(StatType type) => 1UL << (int)type;

    private static ulong MaskOf(IReadOnlyList<StatModifier> modifiers)
    {
        ulong mask = 0;
        for (int i = 0; i < modifiers.Count; i++) mask |= MaskOf(modifiers[i].Type);
        return mask;
    }

    private static string KeyOf(string name, int logId, int sourceId) =>
        logId > 0 ? (sourceId > 0 ? $"#{logId}@{sourceId}" : $"#{logId}") : name;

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
    public string AplSlug => field ??= APL.AplNames.Slug(Def.Name);
    public int LogId => Def.LogId;
    public string Key => Def.Key;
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
    private readonly Dictionary<string, Aura> _auras = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _uptimeMs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SimTime> _activeSince = new(StringComparer.Ordinal);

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
        if (++_finishedTimers < 32 || _finishedTimers * 2 < _timers.Count || _notifying > 0) return;
        _timers.RemoveAll(t => !t.IsActive);
        _finishedTimers = 0;
    }

    private void NotifyTimers(Aura aura)
    {
        var mods = aura.Modifiers;
        bool haste = false;
        for (int i = 0; i < mods.Count && !haste; i++) haste = mods[i].Type is StatType.Haste or StatType.HasteRating;
        if (!haste) return;
        _notifying++;
        try
        {
            int count = _timers.Count;
            for (int i = 0; i < count; i++) _timers[i].Update();
        }
        finally { _notifying--; }
    }

    public event Action<Aura, int, SimTime>? OnGained;

    public event Action<Aura, SimTime>? OnRemoved;

    public event Action<Aura, int, SimTime>? OnStacksLost;

    public IReadOnlyDictionary<string, long> UptimeMs => _uptimeMs;

    public const double ExpiryLagSeconds = 1.0 / 60.0;

    public Aura Apply(AuraDef def, SimTime now, int stacks = 1, int? setStacks = null)
    {
        CleanExpired(now);
        var expires = def.Duration == SimTime.Infinite ? SimTime.Infinite : now + def.Duration + SimTime.FromSeconds(ExpiryLagSeconds);
        if (Find(def) is { } existing)
        {
            int before = existing.Stacks;
            var previousExpiry = existing.ExpiresAt;
            ulong changedStats = 0;
            if (!ReferenceEquals(existing.Def, def) && existing.Def != def)
            {
                changedStats = existing.Def.StatMask | def.StatMask;
                existing = new Aura(def) { AppliedAt = existing.AppliedAt, Stacks = existing.Stacks };
                _auras[def.Key] = existing;
                Place(def.Slot, existing);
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
                double left = (previousExpiry - now).TotalSeconds;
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
        _auras[def.Key] = aura;
        Place(def.Slot, aura);
        Membership++;
        _activeSince[def.Key] = now;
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

    public void Remove(AuraDef def, SimTime now = default) => Remove(def.Key, now);
    public void ConsumeStack(AuraDef def, SimTime now = default, int count = 1) => ConsumeStack(def.Key, now, count);
    public void Extend(AuraDef def, SimTime duration) => Extend(def.Key, duration);

    public Aura? Get(AuraDef def, SimTime now = default)
    {
        CleanExpired(now);
        return Find(def);
    }

    private Aura?[] _bySlot = [];

    private Aura? Find(AuraDef def)
    {
        int slot = def.Slot;
        return slot < _bySlot.Length ? _bySlot[slot] : null;
    }

    private void Place(int slot, Aura? aura)
    {
        if (slot >= _bySlot.Length)
        {
            if (aura == null) return;
            Array.Resize(ref _bySlot, Math.Max(slot + 1, AuraSlots.Count));
        }
        _bySlot[slot] = aura;
    }

    public Aura? Get(string key, SimTime now = default)
    {
        CleanExpired(now);
        return _auras.TryGetValue(key, out var aura) ? aura : null;
    }

    public void Extend(string key, SimTime duration)
    {
        if (_auras.TryGetValue(key, out var aura) && aura.ExpiresAt != SimTime.Infinite)
        {
            aura.ExpiresAt += duration;
            ExpiryChanged(aura.ExpiresAt);
        }
    }

    public void ConsumeStack(string key, SimTime now = default, int count = 1)
    {
        CleanExpired(now);
        if (_auras.TryGetValue(key, out var aura))
        {
            if (aura.Stacks > count)
            {
                int before = aura.Stacks;
                aura.Stacks -= count;
                StatsChanged(aura.Def.StatMask);
                OnStacksLost?.Invoke(aura, before, now);
            }
            else Remove(key, now);
        }
    }

    public void Remove(string key, SimTime now = default)
    {
        if (_auras.Remove(key, out var aura))
        {
            Place(aura.Def.Slot, null);
            Membership++;
            StatsChanged(aura.Def.StatMask);
            if (_activeSince.Remove(key, out var start))
            {
                var endTime = aura.ExpiresAt != SimTime.Infinite && aura.ExpiresAt < now ? aura.ExpiresAt : now;
                long dur = Math.Max(0, (endTime - start).Milliseconds);
                _uptimeMs[key] = _uptimeMs.GetValueOrDefault(key, 0L) + dur;
            }
            OnRemoved?.Invoke(aura, now);
            NotifyTimers(aura);
        }
    }

    public bool HasAura(string key, SimTime now = default)
    {
        CleanExpired(now);
        return _auras.ContainsKey(key);
    }

    public int GetStacks(string key, SimTime now = default)
    {
        CleanExpired(now);
        return _auras.TryGetValue(key, out var aura) ? aura.Stacks : 0;
    }

    public Dictionary<string, Aura>.ValueCollection Active(SimTime now = default)
    {
        CleanExpired(now);
        return _auras.Values;
    }

    public Aura? FindActive(string slug, SimTime now)
    {
        CleanExpired(now);
        foreach (var aura in _auras.Values)
        {
            if (aura.AplSlug == slug || aura.Key == slug) return aura;
        }
        return null;
    }

    public Dictionary<string, int> GetActiveAuraStacks(SimTime now = default)
    {
        CleanExpired(now);
        return _auras.ToDictionary(kv => kv.Key, kv => kv.Value.Stacks, StringComparer.Ordinal);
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
            else Remove(aura.Key, aura.ExpiresAt);
        }
        expired.Clear();
        _expired = expired;
    }

    private void LoseStackOnExpiry(Aura aura)
    {
        var at = aura.ExpiresAt;
        int before = aura.Stacks;
        aura.Stacks--;
        aura.ExpiresAt = at + aura.Duration + SimTime.FromSeconds(ExpiryLagSeconds);
        StatsChanged(aura.Def.StatMask);
        ExpiryChanged(aura.ExpiresAt);
        OnGained?.Invoke(aura, before, at);
        NotifyTimers(aura);
    }

    private List<Aura>? _expired;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Fold(StatType type, double baseValue, SimTime now = default)
    {
        CleanExpired(now);
        int t = (int)type;
        if (_foldVersions[t] != _statVersions[t]) Refold(type);
        return _folds[t].Apply(baseValue);
    }

    private void Refold(StatType type)
    {
        int t = (int)type;
        ulong stat = AuraDef.MaskOf(type);
        var fold = new ModifierFold();
        foreach (var aura in _auras.Values)
        {
            if (!aura.Def.Changes(stat)) continue;
            var mods = aura.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                if (mods[i].Type == type) fold.Accept(mods[i], aura.Stacks);
            }
        }
        _folds[t] = fold;
        _foldVersions[t] = _statVersions[t];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double SumBonuses(StatType type, SimTime now = default)
    {
        CleanExpired(now);
        int t = (int)type;
        if (_bonusVersions[t] != _statVersions[t]) Resum(type);
        return _bonuses[t];
    }

    private void Resum(StatType type)
    {
        int t = (int)type;
        ulong stat = AuraDef.MaskOf(type);
        double sum = 0.0;
        foreach (var aura in _auras.Values)
        {
            if (!aura.Def.Changes(stat)) continue;
            var mods = aura.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                if (mods[i].Type == type) sum += mods[i].Value - 1.0;
            }
        }
        _bonuses[t] = sum;
        _bonusVersions[t] = _statVersions[t];
    }

    public double GetTotalModifier(StatType type, SimTime now = default) => Fold(type, 0.0, now);

    public void ClearAll()
    {
        _auras.Clear();
        Array.Clear(_bySlot);
        Membership++;
        _activeSince.Clear();
        for (int t = 0; t < StatTypes; t++) _statVersions[t]++;
        _nextExpiry = SimTime.Infinite;
        _expiry?.Cancel();
        _expiry = null;
    }

    public void FinalizeUptimes(SimTime combatEndTime)
    {
        foreach (var (key, start) in _activeSince)
        {
            long dur = Math.Max(0, (combatEndTime - start).Milliseconds);
            _uptimeMs[key] = _uptimeMs.GetValueOrDefault(key, 0L) + dur;
        }
        _activeSince.Clear();
    }

    public double GetUptimePercent(string key, SimTime totalCombatDuration)
    {
        if (totalCombatDuration.Milliseconds <= 0) return 0.0;
        return (double)_uptimeMs.GetValueOrDefault(key, 0L) / totalCombatDuration.Milliseconds * 100.0;
    }
}
