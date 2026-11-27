using System.Text.Json;

namespace FellowshipSim.Tests;

/// <summary>
/// The log's unmitigated damage an enemy's hits deal each member, for the healers' sim tests' log side. A hit with no
/// <c>unmitigatedAmount</c> (a miss, dodge or parry) counts the mean <c>unmitigatedAmount</c> of its ability's landed hits on
/// the member in the file, the rule of <see cref="Core.Domain.TankMemberShares"/>: the sim's members avoid no hit, so the
/// sim's unmitigated amount has each hit. Logs: the tank's avoided hits are 0.13 to 0.94 of its landed unmitigated damage in
/// the nine healer fights (data/research/tank-healer/party-tank-effects/avoided.txt), 1,448 hits in p8VJDcBdxa7ghqG3 fight
/// 124 (Xavian).
/// </summary>
public sealed class LoggedUnmitigatedTaken
{
    private readonly Dictionary<(string Member, int Ability), (double Sum, int Landed, int Avoided)> _hits = [];

    /// <summary>A <c>damage</c> event of an enemy's <paramref name="ability"/> on <paramref name="member"/>.</summary>
    public void Add(string member, int ability, JsonElement damage)
    {
        var h = _hits.GetValueOrDefault((member, ability));
        _hits[(member, ability)] = damage.TryGetProperty("unmitigatedAmount", out var u) && u.ValueKind == JsonValueKind.Number
            ? (h.Sum + u.GetDouble(), h.Landed + 1, h.Avoided)
            : (h.Sum, h.Landed, h.Avoided + 1);
    }

    /// <summary>Each member's unmitigated damage over <paramref name="seconds"/>.</summary>
    public Dictionary<string, double> PerSecond(double seconds) => _hits
        .GroupBy(h => h.Key.Member)
        .ToDictionary(g => g.Key, g => g.Sum(h => h.Value.Sum + (h.Value.Landed > 0 ? h.Value.Avoided * h.Value.Sum / h.Value.Landed : 0)) / seconds);
}
