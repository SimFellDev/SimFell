namespace FellowshipSim.Engine.Replay;

public sealed class LogAuraTimeline
{
    private readonly List<LogAura> _events;
    private readonly HashSet<int> _tracked;
    private readonly Dictionary<int, string> _names = new();

    public LogAuraTimeline(IEnumerable<LogAura> playerAuraEvents, IEnumerable<int> modeledLogIds, Func<int, int> engineStacks,
        IEnumerable<PlayerTick>? playerTicks = null)
    {
        _engineStacks = engineStacks;
        _events = WithoutReplacedRemovals(InhibitedAuras.Read(playerAuraEvents.OrderBy(e => e.Time).ToList()), playerTicks ?? []);
        _tracked = modeledLogIds.ToHashSet();
        foreach (var auraEvent in _events)
        {
            if (_names.TryAdd(auraEvent.AbilityId, auraEvent.AbilityName) && auraEvent.Type is LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff) _initial[auraEvent.AbilityId] = 1;
        }
    }

    private readonly Dictionary<int, int> _initial = new();
    private readonly Func<int, int> _engineStacks;

    public const double ReplacedRemovalSeconds = 0.005;

    private static List<LogAura> WithoutReplacedRemovals(List<LogAura> events, IEnumerable<PlayerTick> playerTicks)
    {
        var ticks = playerTicks.GroupBy(t => new TickSource(t.AbilityId, t.Source)).ToDictionary(g => g.Key, g => g.Select(t => t.Time).Order().ToList());
        if (ticks.Count == 0) return events;
        var dropped = new HashSet<LogAura>();
        for (var i = 0; i < events.Count; i++)
        {
            var removal = events[i];
            if (removal.Type is not (LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff)) continue;
            if (!ticks.TryGetValue(new TickSource(removal.AbilityId, removal.Source.Id), out var times)) continue;
            var replaced = false;
            for (var j = i - 1; j >= 0 && removal.Time - events[j].Time <= ReplacedRemovalSeconds; j--)
            {
                var auraEvent = events[j];
                if (auraEvent.AbilityId == removal.AbilityId && auraEvent.Source.Id == removal.Source.Id && auraEvent.Type is LogAuraType.ApplyBuff or LogAuraType.ApplyDebuff) { replaced = true; break; }
            }
            if (!replaced) continue;
            var next = double.PositiveInfinity;
            for (var j = i + 1; j < events.Count; j++)
                if (events[j].AbilityId == removal.AbilityId) { next = events[j].Time; break; }
            var tick = times.BinarySearch(removal.Time);
            tick = tick < 0 ? ~tick : tick + 1;
            while (tick < times.Count && times[tick] <= removal.Time) tick++;
            if (tick < times.Count && times[tick] < next) dropped.Add(removal);
        }
        return dropped.Count == 0 ? events : events.Where(e => !dropped.Contains(e)).ToList();
    }

    public bool IsTracked(int logId) => logId > 0 && _tracked.Contains(logId);

    public string NameOf(int logId) => _names.TryGetValue(logId, out var name) ? $"{name} ({logId})" : logId.ToString();

    public Dictionary<int, int> TrackedStateAt(double time) =>
        StacksAt(time).Where(kv => kv.Value > 0 && IsTracked(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);

    public IEnumerable<double> ChangeTimesBetween(double from, double to) =>
        _events.Where(e => e.Time >= from && e.Time <= to).Select(e => e.Time).Distinct();

    public bool GainedAfterAbsence(int logId, double time, double seconds)
    {
        var gained = false;
        foreach (var auraEvent in _events)
        {
            if (auraEvent.AbilityId != logId || auraEvent.Time < time - seconds) continue;
            if (auraEvent.Time > time + seconds) break;
            if (auraEvent.Time < time - ShownBeforeCastSeconds) return false;
            gained |= auraEvent.Type is LogAuraType.ApplyBuff or LogAuraType.ApplyDebuff;
        }
        return gained && StacksAt(time - seconds).GetValueOrDefault(logId) == 0;
    }

    private const double ShownBeforeCastSeconds = 0.001;

    public List<string> UntrackedActiveAt(double time) =>
        StacksAt(time).Where(kv => kv.Value > 0 && !IsTracked(kv.Key)).Select(kv => _names[kv.Key]).OrderBy(n => n).ToList();

    private Dictionary<int, int> StacksAt(double time)
    {
        var stacks = new Dictionary<int, int>(_initial);
        foreach (var auraEvent in _events)
        {
            if (auraEvent.Time > time) break;
            switch (auraEvent.Type)
            {
                case LogAuraType.ApplyBuff or LogAuraType.ApplyDebuff or LogAuraType.ApplyBuffStack or LogAuraType.ApplyDebuffStack or LogAuraType.RemoveBuffStack or LogAuraType.RemoveDebuffStack:
                    stacks[auraEvent.AbilityId] = auraEvent.Stack == InhibitedAuras.StackNotLogged ? _engineStacks(auraEvent.AbilityId) : auraEvent.Stack ?? 1;
                    break;
                case LogAuraType.RefreshBuff or LogAuraType.RefreshDebuff:
                    if (stacks.GetValueOrDefault(auraEvent.AbilityId) == 0) stacks[auraEvent.AbilityId] = auraEvent.Stack ?? 1;
                    break;
                case LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff:
                    stacks[auraEvent.AbilityId] = 0;
                    break;
            }
        }
        return stacks;
    }

    private readonly record struct TickSource(int AbilityId, int Source);
}
