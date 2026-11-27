using System.Runtime.CompilerServices;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The log's casts of an ability with <see cref="Ability.HealsAnAlly"/> that heal. The log names no target for any cast of
/// Twilight Skybolt (156) or Temporal Barrage (1926): target -1 on every one of them over the nine Aeona slices of
/// <c>Heroes/Aeona/NOTES.md</c>. A cast that heals has heals of the ability's ID and no hit of it. A cast heals when the
/// first of the player's events of its ability's ID from the cast to the next cast of it is a heal, with no hit of that ID
/// in the heal's server frame. Temporal Barrage's Relay heals of 1926 come in the frame of their hit (PFtrX9RZJxmv1QfT
/// fight 2 @ 16.270: a heal of 767 and a hit of 697), so a damaging cast's first event has a hit beside it. Combat logs:
/// 87 of 772 Temporal Barrage casts and 77 of 830 Twilight Skybolt casts heal over the nine slices.
/// </summary>
public static class LoggedHealCasts
{
    private sealed record Events(double[] Casts, double[] Hits, LogHeal[] Heals);

    // Built once per script and ability: free dice replays one script many times, on several threads.
    private static readonly ConditionalWeakTable<ReplayScript, Dictionary<int, Events>> _byScript = new();

    /// <summary>
    /// The player the log's <paramref name="cast"/> heals first, when the cast heals: its ability's first event by the player
    /// from the cast on is a heal, before the next cast of the ability, with no hit of the ability's ID within
    /// <paramref name="frameSeconds"/> of it. Null for a cast with a hit.
    /// </summary>
    public static int? HealedPlayer(ReplayScript script, ReplayCommand cast, double frameSeconds)
    {
        var events = EventsOf(script, cast.AbilityId);
        double from = cast.Time - frameSeconds;
        int next = Array.FindIndex(events.Casts, t => t > cast.Time + frameSeconds);
        double until = next < 0 ? double.MaxValue : events.Casts[next] - frameSeconds;
        int first = Array.FindIndex(events.Heals, h => h.Time >= from);
        if (first < 0 || events.Heals[first] is not { } heal || heal.Time > until) return null;
        int i = Array.BinarySearch(events.Hits, from);
        if (i < 0) i = ~i;
        if (i < events.Hits.Length && events.Hits[i] <= heal.Time + frameSeconds) return null;
        return heal.Target;
    }

    private static Events EventsOf(ReplayScript script, int abilityId)
    {
        var all = _byScript.GetValue(script, _ => new Dictionary<int, Events>());
        lock (all)
        {
            if (all.TryGetValue(abilityId, out var known)) return known;
            int player = script.Player.Id;
            var events = new Events(
                script.Commands.Where(c => c.IsPlayerAction && c.AbilityId == abilityId).Select(c => c.Time).Order().ToArray(),
                script.Observations.Damage.Where(d => d.AbilityId == abilityId).Select(d => d.Time).Order().ToArray(),
                script.Observations.Heals.Where(h => h.Source == player && h.AbilityId == abilityId).OrderBy(h => h.Time).ToArray());
            all[abilityId] = events;
            return events;
        }
    }
}
