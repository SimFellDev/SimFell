using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Engine.Replay;

public static class InhibitedAuras
{
    public const int StackNotLogged = -1;

    private const double SwitchSeconds = 0.002;

    private static readonly Dictionary<int, int> InhibitorByLogId = new()
    {
        [DeadlyScheme.Stacks.LogId] = DeadlyScheme.Active.LogId,
    };

    public static List<LogAura> Read(List<LogAura> events)
    {
        var read = events;
        foreach (var (effect, inhibitor) in InhibitorByLogId)
        {
            if (read.Any(e => e.AbilityId == inhibitor)) read = ReadEffect(read, effect, inhibitor);
        }
        return read;
    }

    private static List<LogAura> ReadEffect(List<LogAura> events, int effect, int inhibitor)
    {
        var inhibited = InhibitedSpans(events, inhibitor);
        var read = new List<LogAura>(events.Count);
        var off = false;
        int? held = null;
        for (var i = 0; i < events.Count; i++)
        {
            var auraEvent = events[i];
            if (auraEvent.AbilityId != effect)
            {
                read.Add(auraEvent);
                continue;
            }
            if (!off)
            {
                read.Add(auraEvent);
                if (auraEvent.AuraType == LogAuraType.RemoveBuff && inhibited.Any(s => Overlaps(s, auraEvent.Time, NextReturn(events, i, effect))))
                {
                    off = true;
                    held = null;
                }
                continue;
            }
            if (auraEvent.AuraType != LogAuraType.ApplyBuff)
            {
                held = auraEvent.Stack;
                continue;
            }
            off = false;
            read.Add(new LogAura
            {
                Time = auraEvent.Time,
                Type = auraEvent.Type,
                AbilityId = auraEvent.AbilityId,
                AbilityName = auraEvent.AbilityName,
                Source = auraEvent.Source,
                Target = auraEvent.Target,
                Stack = auraEvent.Stack ?? held ?? StackNotLogged,
                DurationMs = auraEvent.DurationMs,
                ExtraAbilityId = auraEvent.ExtraAbilityId,
            });
        }
        return read;
    }

    private static List<TimeWindow> InhibitedSpans(List<LogAura> events, int inhibitor)
    {
        var spans = new List<TimeWindow>();
        double? on = null;
        foreach (var auraEvent in events.Where(e => e.AbilityId == inhibitor))
        {
            if (auraEvent.AuraType == LogAuraType.ApplyBuff)
            {
                on ??= auraEvent.Time;
            }
            else if (auraEvent.AuraType == LogAuraType.RemoveBuff && on is { } from)
            {
                spans.Add(new TimeWindow(from, auraEvent.Time));
                on = null;
            }
        }
        if (on is { } open) spans.Add(new TimeWindow(open, double.PositiveInfinity));
        return spans;
    }

    private static double NextReturn(List<LogAura> events, int from, int effect)
    {
        for (var i = from + 1; i < events.Count; i++)
        {
            if (events[i].AbilityId == effect && events[i].AuraType == LogAuraType.ApplyBuff) return events[i].Time;
        }
        return double.PositiveInfinity;
    }

    private static bool Overlaps(TimeWindow span, double from, double to) =>
        span.Start <= to + SwitchSeconds && from - SwitchSeconds <= span.End;
}
