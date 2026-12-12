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
            var e = events[i];
            if (e.AbilityId != effect)
            {
                read.Add(e);
                continue;
            }
            if (!off)
            {
                read.Add(e);
                if (e.AuraType == LogAuraType.RemoveBuff && inhibited.Any(s => Overlaps(s, e.Time, NextReturn(events, i, effect))))
                {
                    off = true;
                    held = null;
                }
                continue;
            }
            if (e.AuraType != LogAuraType.ApplyBuff)
            {
                held = e.Stack;
                continue;
            }
            off = false;
            read.Add(new LogAura
            {
                Time = e.Time,
                Type = e.Type,
                AbilityId = e.AbilityId,
                AbilityName = e.AbilityName,
                Source = e.Source,
                Target = e.Target,
                Stack = e.Stack ?? held ?? StackNotLogged,
                DurationMs = e.DurationMs,
                ExtraAbilityId = e.ExtraAbilityId,
            });
        }
        return read;
    }

    private static List<(double From, double To)> InhibitedSpans(List<LogAura> events, int inhibitor)
    {
        var spans = new List<(double From, double To)>();
        double? on = null;
        foreach (var e in events.Where(e => e.AbilityId == inhibitor))
        {
            if (e.AuraType == LogAuraType.ApplyBuff)
            {
                on ??= e.Time;
            }
            else if (e.AuraType == LogAuraType.RemoveBuff && on is { } from)
            {
                spans.Add((from, e.Time));
                on = null;
            }
        }
        if (on is { } open) spans.Add((open, double.PositiveInfinity));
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

    private static bool Overlaps((double From, double To) span, double from, double to) =>
        span.From <= to + SwitchSeconds && from - SwitchSeconds <= span.To;
}
