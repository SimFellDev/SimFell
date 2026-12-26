using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Reports;

public sealed record SimReportIcons(IReadOnlyDictionary<string, string> Ids, IReadOnlyDictionary<string, string> Names)
{
    private readonly record struct IconUse(int Id, string Name);

    public static SimReportIcons Of(SimResult result)
    {
        IEnumerable<IconUse> uses =
        [
            .. result.AbilityDps.Keys.Select(n => new IconUse(0, n)),
            .. (result.Abilities ?? []).Select(a => new IconUse(a.Id, a.Name)),
            .. (result.Buffs ?? []).Select(b => new IconUse(b.LogId, b.Name)),
            .. (result.Casts ?? []).Select(c => new IconUse(c.Id, c.Name)),
            .. (result.Hits ?? []).Select(h => new IconUse(h.Id, h.Name)),
            .. (result.DamageTaken ?? []).Select(t => new IconUse(t.Id, t.Name)),
            .. (result.Healing ?? []).Select(h => new IconUse(h.Id, h.Name)),
            .. (result.HitsTaken ?? []).Select(t => new IconUse(t.Id, t.Name)),
            .. (result.Heals ?? []).Select(h => new IconUse(h.Id, h.Name)),
            .. (result.PartyDamageTaken?.ByAbility ?? []).Select(t => new IconUse(t.Id, t.Name)),
            .. (result.Deaths?.ByAbility ?? []).Select(d => new IconUse(d.Id, d.Name)),
            .. (result.PartyDeaths?.Members ?? []).SelectMany(m => m.ByAbility ?? []).Select(d => new IconUse(d.Id, d.Name)),
            .. (result.DeathEvents ?? []).Select(d => new IconUse(d.Id, d.Name)),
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
