using System.Runtime.CompilerServices;

namespace FellowshipSim.Engine.Replay;

public static class LoggedHealCasts
{
    private sealed record Events(double[] Casts, double[] Hits, LogHeal[] Heals);

    private static readonly ConditionalWeakTable<ReplayScript, Dictionary<int, Events>> _byScript = new();

    public static int? HealedPlayer(ReplayScript script, ReplayCommand cast, double frameSeconds)
    {
        var events = EventsOf(script, cast.AbilityId);
        var from = cast.Time - frameSeconds;
        var next = Array.FindIndex(events.Casts, t => t > cast.Time + frameSeconds);
        var until = next < 0 ? double.MaxValue : events.Casts[next] - frameSeconds;
        var first = Array.FindIndex(events.Heals, h => h.Time >= from);
        if (first < 0 || events.Heals[first] is not { } heal || heal.Time > until) return null;
        var at = Array.BinarySearch(events.Hits, from);
        if (at < 0) at = ~at;
        if (at < events.Hits.Length && events.Hits[at] <= heal.Time + frameSeconds) return null;
        return heal.Target;
    }

    private static Events EventsOf(ReplayScript script, int abilityId)
    {
        var all = _byScript.GetValue(script, _ => new Dictionary<int, Events>());
        lock (all)
        {
            if (all.TryGetValue(abilityId, out var known)) return known;
            var player = script.Player.Id;
            var events = new Events(
                script.Commands.Where(c => c.IsPlayerAction && c.AbilityId == abilityId).Select(c => c.Time).Order().ToArray(),
                script.Observations.Damage.Where(d => d.AbilityId == abilityId).Select(d => d.Time).Order().ToArray(),
                script.Observations.Heals.Where(h => h.Source == player && h.AbilityId == abilityId).OrderBy(h => h.Time).ToArray());
            all[abilityId] = events;
            return events;
        }
    }
}
