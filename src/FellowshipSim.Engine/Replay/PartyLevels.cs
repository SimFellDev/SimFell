using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// Each party member's enemy hits of a whole-fight file by level (<see cref="MemberLevels"/>), beside a sim of one of its
/// players: the hits <see cref="PatternReader.Hits"/> counts, the heals and the absorbs on each member by their source (an
/// absorb of a counted hit alone), and the members' deaths.
/// </summary>
internal static class PartyLevels
{
    /// <summary>
    /// The members of <paramref name="wholeFight"/> with <paramref name="simulatedPlayer"/> as the simulated one, and the
    /// fight's seconds. <paramref name="excludedAuras"/> are the log IDs of the auras whose hits the class sums outside leave out.
    /// </summary>
    public static (IReadOnlyList<MemberLevels> Members, double Seconds) Read(ReadOnlyMemory<byte> wholeFight, int simulatedPlayer,
        IReadOnlySet<int>? excludedAuras = null)
    {
        var party = FightParty.Read(wholeFight);
        var members = party.Members.ToDictionary(m => m.ActorId, m => new MemberLevels(m.ActorId, m.Hero,
            GameHeroData.ByName(m.Hero)?.Role ?? Role.Dps, m.MaxHealth, m.ActorId == simulatedPlayer));
        var armor = party.Members.ToDictionary(m => m.ActorId, m => m.Armor);
        var head = RawFightHead.Read(wholeFight.Span);
        double start = Num(head["fight"]["startTime"]), end = Num(head["fight"]["endTime"]);
        var hits = PatternReader.Hits(wholeFight);
        var counted = hits.Select(h => (h.Target, Math.Round(h.Time * 1000))).ToHashSet();

        // The excluded auras' windows on each member, and the heals, absorbs and deaths.
        var windows = members.Keys.ToDictionary(k => k, _ => new List<(double Start, double End)>());
        var open = members.Keys.ToDictionary(k => k, _ => new Dictionary<int, double>());
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            if (e.TargetId is not { } target || !members.TryGetValue(target, out var member)) return;
            double amount = e.Amount.Token == System.Text.Json.JsonTokenType.Number && double.TryParse(e.Amount.Of(wholeFight.Span),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : 0;
            int source = e.SourceId ?? -1;
            int ability = (int)e.AbilityGameId;
            switch (e.Type)
            {
                case RawEventType.Heal when amount > 0 && members.ContainsKey(source):
                    if (source == simulatedPlayer) member.SimulatedHeals += amount;
                    else if (source == target) member.OwnHeals += amount;
                    else member.PartyHeals += amount;
                    break;
                case RawEventType.Absorbed when amount > 0 && members.ContainsKey(source) && e.AttackerId is { } attacker && !members.ContainsKey(attacker)
                    && counted.Contains((target, Math.Round(e.Timestamp))):
                    if (source == simulatedPlayer) member.SimulatedAbsorbs += amount;
                    else if (source == target) member.OwnAbsorbs += amount;
                    else member.PartyAbsorbs += amount;
                    break;
                case RawEventType.Death:
                    member.Deaths++;
                    foreach (var (_, at) in open[target]) windows[target].Add((at, e.Timestamp));
                    open[target].Clear();
                    break;
                case RawEventType.ApplyBuff or RawEventType.ApplyBuffStack or RawEventType.RefreshBuff when excludedAuras?.Contains(ability) == true:
                    open[target].TryAdd(ability, e.Timestamp);
                    break;
                case RawEventType.RemoveBuff when open[target].Remove(ability, out double from):
                    windows[target].Add((from, e.Timestamp));
                    break;
            }
        });
        foreach (var (id, auras) in open) foreach (var (_, at) in auras) windows[id].Add((at, end));
        // Each member's windows merged in time order, walked once with the hits (which come in time order).
        var merged = windows.ToDictionary(w => w.Key, w => Merge(w.Value));
        var next = members.Keys.ToDictionary(k => k, _ => 0);

        foreach (var h in hits)
        {
            if (!members.TryGetValue(h.Target, out var m)) continue;
            int c = (int)h.Class;
            m.Unmitigated += h.Counted;
            m.BeforeAbsorbs += h.BeforeAbsorbs;
            m.HealthLost += h.HealthLost;
            m.HitCount++;
            m.UnmitigatedByClass[c] += h.Counted;
            m.BeforeAbsorbsByClass[c] += h.BeforeAbsorbs;
            double ms = h.Time * 1000;
            var own = merged[h.Target];
            int i = next[h.Target];
            while (i < own.Count && own[i].End < ms) i++;
            next[h.Target] = i;
            if (!(i < own.Count && own[i].Start <= ms))
            {
                m.UnmitigatedOutside[c] += h.Counted;
                m.BeforeAbsorbsOutside[c] += h.BeforeAbsorbs;
                if (!h.Avoided) m.LandedOutside[c]++;
                if (!h.Avoided) m.FormulaOutside += h.Unmitigated * ((h.Flags & EffectCalculationFlags.Armor) != 0 ? DamageTakenFormula.ArmorMultiplier(armor[h.Target]) : 1.0);
            }
            if (h.BeforeAbsorbs > 0) m.Hits.Add(((ms - start) / 1000, h.BeforeAbsorbs));
            if (h.Avoided) continue;
            if (h.Absorbed <= 0)
            {
                m.Unabsorbed[0] += h.Unmitigated;
                m.Unabsorbed[1] += h.Amount;
            }
            else if (h.AbsorbLeft <= 0)
            {
                m.AbsorbedSpent[0] += h.Unmitigated;
                m.AbsorbedSpent[1] += h.Amount;
                m.AbsorbedSpent[2] += h.Absorbed;
            }
        }
        return ([.. members.Values], (end - start) / 1000);
    }

    private static List<(double Start, double End)> Merge(List<(double Start, double End)> windows)
    {
        var merged = new List<(double Start, double End)>();
        foreach (var w in windows.OrderBy(w => w.Start))
        {
            if (merged.Count > 0 && w.Start <= merged[^1].End) merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, w.End));
            else merged.Add(w);
        }
        return merged;
    }
}
