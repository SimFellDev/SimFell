using System.Text.Json;

namespace FellowshipSim.Tests;

public sealed class LoggedUnmitigatedTaken
{
    private readonly Dictionary<(string Member, int Ability), (double Sum, int Landed, int Avoided)> _hits = [];

    public void Add(string member, int ability, JsonElement damage)
    {
        var h = _hits.GetValueOrDefault((member, ability));
        _hits[(member, ability)] = damage.TryGetProperty("unmitigatedAmount", out var u) && u.ValueKind == JsonValueKind.Number
            ? (h.Sum + u.GetDouble(), h.Landed + 1, h.Avoided)
            : (h.Sum, h.Landed, h.Avoided + 1);
    }

    public Dictionary<string, double> PerSecond(double seconds) => _hits
        .GroupBy(h => h.Key.Member)
        .ToDictionary(g => g.Key, g => g.Sum(h => h.Value.Sum + (h.Value.Landed > 0 ? h.Value.Avoided * h.Value.Sum / h.Value.Landed : 0)) / seconds);
}
