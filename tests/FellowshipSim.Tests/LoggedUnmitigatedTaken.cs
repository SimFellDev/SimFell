using System.Text.Json;

namespace FellowshipSim.Tests;

public sealed class LoggedUnmitigatedTaken
{
    private readonly record struct HitKey(string Member, int Ability);

    private readonly record struct HitTally(double Sum, int Landed, int Avoided);

    private readonly Dictionary<HitKey, HitTally> _hits = [];

    public void Add(string member, int ability, JsonElement damage)
    {
        var key = new HitKey(member, ability);
        var tally = _hits.GetValueOrDefault(key);
        _hits[key] = damage.TryGetProperty("unmitigatedAmount", out var unmitigated) && unmitigated.ValueKind == JsonValueKind.Number
            ? new(tally.Sum + unmitigated.GetDouble(), tally.Landed + 1, tally.Avoided)
            : new(tally.Sum, tally.Landed, tally.Avoided + 1);
    }

    public Dictionary<string, double> PerSecond(double seconds) => _hits
        .GroupBy(h => h.Key.Member)
        .ToDictionary(g => g.Key, g => g.Sum(h => h.Value.Sum + (h.Value.Landed > 0 ? h.Value.Avoided * h.Value.Sum / h.Value.Landed : 0)) / seconds);
}
