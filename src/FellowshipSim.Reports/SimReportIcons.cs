using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Reports;

public sealed record SimReportIcons(IReadOnlyDictionary<string, string> Ids, IReadOnlyDictionary<string, string> Names)
{
    public static SimReportIcons Of(SimResult result)
    {
        IEnumerable<(int Id, string Name)> uses =
        [
            .. result.AbilityDps.Keys.Select(n => (0, n)),
            .. (result.Abilities ?? []).Select(a => (a.Id, a.Name)),
            .. (result.Buffs ?? []).Select(b => (b.LogId, b.Name)),
            .. (result.Casts ?? []).Select(c => (c.Id, c.Name)),
            .. (result.Hits ?? []).Select(h => (h.Id, h.Name)),
            .. (result.DamageTaken ?? []).Select(t => (t.Id, t.Name)),
            .. (result.Healing ?? []).Select(h => (h.Id, h.Name)),
            .. (result.HitsTaken ?? []).Select(t => (t.Id, t.Name)),
            .. (result.Heals ?? []).Select(h => (h.Id, h.Name)),
            .. (result.PartyDamageTaken?.ByAbility ?? []).Select(t => (t.Id, t.Name)),
            .. (result.Deaths?.ByAbility ?? []).Select(d => (d.Id, d.Name)),
            .. (result.DeathEvents ?? []).Select(d => (d.Id, d.Name)),
        ];
        var ids = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var names = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, name) in uses.Distinct())
        {
            if (LogIcons.UrlOf(id) is { } byId) ids[id.ToString(System.Globalization.CultureInfo.InvariantCulture)] = byId;
            if (GameIcons.Names.GetValueOrDefault(name) is { } byName) names[name] = byName;
        }
        return new SimReportIcons(ids, names);
    }
}
