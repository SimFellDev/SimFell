using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

internal static class PartyLevels
{
    public static FightLevels Read(ReadOnlyMemory<byte> wholeFight, int simulatedPlayer,
        IReadOnlySet<int>? excludedAuras = null)
    {
        var party = FightParty.Read(wholeFight);
        var members = party.Members.ToDictionary(m => m.ActorId, m => new MemberLevels(m.ActorId, m.Hero,
            GameHeroData.ByName(m.Hero)?.Role ?? Role.Dps, m.MaxHealth, m.ActorId == simulatedPlayer));
        var armor = party.Members.ToDictionary(m => m.ActorId, m => m.Armor);
        var head = RawFightHead.Read(wholeFight.Span);
        var start = Num(head[RawFightFile.Fight][FellowshipLogsFields.StartTime]);
        var end = Num(head[RawFightFile.Fight][FellowshipLogsFields.EndTime]);
        var hits = PatternReader.Hits(wholeFight);
        var counted = hits.Select(h => new TimedTarget(h.Target, Math.Round(h.Time * SimTime.MillisecondsPerSecond))).ToHashSet();

        var windows = members.Keys.ToDictionary(k => k, _ => new List<TimeWindow>());
        var open = members.Keys.ToDictionary(k => k, _ => new Dictionary<int, double>());
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            if (e.TargetId is not { } target || !members.TryGetValue(target, out var member)) return;
            var amount = e.Amount.Token == System.Text.Json.JsonTokenType.Number && double.TryParse(e.Amount.Of(wholeFight.Span),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : 0;
            var source = e.SourceId ?? -1;
            var ability = (int)e.AbilityGameId;
            switch (e.Type)
            {
                case RawEventType.Heal when amount > 0 && members.ContainsKey(source):
                    if (source == simulatedPlayer) member.SimulatedHeals += amount;
                    else if (source == target) member.OwnHeals += amount;
                    else member.PartyHeals += amount;
                    break;
                case RawEventType.Absorbed when amount > 0 && members.ContainsKey(source) && e.AttackerId is { } attacker && !members.ContainsKey(attacker)
                    && counted.Contains(new TimedTarget(target, Math.Round(e.Timestamp))):
                    if (source == simulatedPlayer) member.SimulatedAbsorbs += amount;
                    else if (source == target) member.OwnAbsorbs += amount;
                    else member.PartyAbsorbs += amount;
                    break;
                case RawEventType.Death:
                    member.Deaths++;
                    foreach (var (_, at) in open[target]) windows[target].Add(new TimeWindow(at, e.Timestamp));
                    open[target].Clear();
                    break;
                case RawEventType.ApplyBuff or RawEventType.ApplyBuffStack or RawEventType.RefreshBuff when excludedAuras?.Contains(ability) == true:
                    open[target].TryAdd(ability, e.Timestamp);
                    break;
                case RawEventType.RemoveBuff when open[target].Remove(ability, out var from):
                    windows[target].Add(new TimeWindow(from, e.Timestamp));
                    break;
            }
        });
        foreach (var (id, auras) in open) foreach (var (_, at) in auras) windows[id].Add(new TimeWindow(at, end));
        var merged = windows.ToDictionary(w => w.Key, w => Merge(w.Value));
        var next = members.Keys.ToDictionary(k => k, _ => 0);

        foreach (var hit in hits)
        {
            if (!members.TryGetValue(hit.Target, out var member)) continue;
            var damageClass = (int)hit.Class;
            member.Unmitigated += hit.Counted;
            member.BeforeAbsorbs += hit.BeforeAbsorbs;
            member.HealthLost += hit.HealthLost;
            member.HitCount++;
            member.UnmitigatedByClass[damageClass] += hit.Counted;
            member.BeforeAbsorbsByClass[damageClass] += hit.BeforeAbsorbs;
            var milliseconds = hit.Time * SimTime.MillisecondsPerSecond;
            var own = merged[hit.Target];
            var at = next[hit.Target];
            while (at < own.Count && own[at].End < milliseconds) at++;
            next[hit.Target] = at;
            if (!(at < own.Count && own[at].Start <= milliseconds))
            {
                member.UnmitigatedOutside[damageClass] += hit.Counted;
                member.BeforeAbsorbsOutside[damageClass] += hit.BeforeAbsorbs;
                if (!hit.Avoided) member.LandedOutside[damageClass]++;
                if (!hit.Avoided) member.FormulaOutside += hit.Unmitigated * ((hit.Flags & EffectCalculationFlags.Armor) != 0 ? DamageTakenFormula.ArmorMultiplier(armor[hit.Target]) : 1.0);
            }
            if (hit.BeforeAbsorbs > 0) member.Hits.Add(new TimedHit((milliseconds - start) / SimTime.MillisecondsPerSecond, hit.BeforeAbsorbs));
            if (hit.Avoided || hit.Immune) continue;
            if (hit.Absorbed <= 0)
            {
                member.Unabsorbed[MemberLevels.UnmitigatedPart] += hit.Unmitigated;
                member.Unabsorbed[MemberLevels.AmountPart] += hit.Amount;
            }
            else if (hit.AbsorbLeft <= 0)
            {
                member.AbsorbedSpent[MemberLevels.UnmitigatedPart] += hit.Unmitigated;
                member.AbsorbedSpent[MemberLevels.AmountPart] += hit.Amount;
                member.AbsorbedSpent[MemberLevels.AbsorbedPart] += hit.Absorbed;
            }
        }
        return new FightLevels([.. members.Values], (end - start) / SimTime.MillisecondsPerSecond);
    }

    private static List<TimeWindow> Merge(List<TimeWindow> windows)
    {
        var merged = new List<TimeWindow>();
        foreach (var window in windows.OrderBy(w => w.Start))
        {
            if (merged.Count > 0 && window.Start <= merged[^1].End) merged[^1] = new TimeWindow(merged[^1].Start, Math.Max(merged[^1].End, window.End));
            else merged.Add(window);
        }
        return merged;
    }

    private readonly record struct TimedTarget(int Target, double Milliseconds);
}
