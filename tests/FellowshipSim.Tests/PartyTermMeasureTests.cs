using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class PartyTermMeasureTests(ITestOutputHelper output)
{
    private readonly record struct FightTerms(string Fight, double Mitigation, double Sustain, double Rate);

    private readonly record struct MemberKey(Role Role, string Hero);

    private readonly record struct TargetAbility(int Target, long Ability);

    private readonly record struct PoolHits(IEnumerable<LoggedHit> Hits, int At);

    private readonly record struct PoolLabel(string Name, int At);

    private sealed class Sums
    {
        public readonly double[] Level1 = new double[3], Level2 = new double[3];
        public double Formula, Landed, BeforeAbsorbs, Answered, Seconds, Deaths;
        public readonly List<FightTerms> Fights = [];
    }

    [Fact]
    public void A_Party_Members_Terms_Over_The_Patch()
    {
        if (Environment.GetEnvironmentVariable("PARTY_TERMS") != "1") return;
        var byHero = new Dictionary<MemberKey, Sums>();
        var absorbCheck = new double[5];
        var poolCheck = new double[8];
        var bossWindows = 0.0;
        var bossDeaths = 0.0;
        var bossMs = 0.0;
        var files = 0;
        foreach (var path in WholeFightFiles.All())
        {
            var raw = File.ReadAllBytes(path);
            using (var summary = WholeFight.ToDungeonFight(raw))
            {
                var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
                if (!GamePatch.Current.Covers(start, null) || WholeFightFiles.DifficultyOf(summary) == null) continue;
            }
            var party = FightParty.Read(raw);
            var healer = party.Members.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Healer);
            if (healer == null) continue;
            files++;
            var fight = Path.GetFileName(path)[..^".raw.json".Length];
            var (members, seconds) = PartyLevels.Read(raw, healer.ActorId, MemberDamageTakenAuras.All);
            var windows = PatternReader.BossWindows(raw);
            var ids = party.Members.Select(m => m.ActorId).ToHashSet();
            bossWindows += windows.Count;
            bossMs += windows.Sum(w => w.End - w.Start);
            var head = RawFightHead.Read(raw);
            RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
            {
                var at = e.Timestamp;
                if (e.Type == RawEventType.Death && e.TargetId is { } targetId && ids.Contains(targetId) && windows.Any(w => at >= w.Start && at <= w.End)) bossDeaths++;
            });
            foreach (var hitGroup in PatternReader.Hits(raw).Where(h => !h.Avoided).GroupBy(h => new TargetAbility(h.Target, h.Ability)))
            {
                var none = hitGroup.Where(h => h.Absorbed <= 0).ToList();
                var unmitigatedTotal = none.Sum(h => h.Unmitigated);
                if (unmitigatedTotal <= 0) continue;
                var rate = none.Sum(h => h.Amount) / unmitigatedTotal;
                foreach (var (hits, at) in new[] { new PoolHits(hitGroup.Where(h => h.Absorbed > 0 && h.AbsorbLeft <= 0), 0), new PoolHits(hitGroup.Where(h => h.Absorbed > 0 && h.AbsorbLeft > 0), 4) })
                {
                    foreach (var hit in hits)
                    {
                        poolCheck[at] += hit.Unmitigated * rate;
                        poolCheck[at + 1] += hit.Amount;
                        poolCheck[at + 2] += hit.Absorbed;
                        poolCheck[at + 3] += 1;
                    }
                }
            }
            foreach (var member in members)
            {
                absorbCheck[0] += member.Unabsorbed[0];
                absorbCheck[1] += member.Unabsorbed[1];
                absorbCheck[2] += member.AbsorbedSpent[0];
                absorbCheck[3] += member.AbsorbedSpent[1];
                absorbCheck[4] += member.AbsorbedSpent[2];
                var key = new MemberKey(member.Role, member.Hero);
                if (!byHero.TryGetValue(key, out var sums)) byHero[key] = sums = new Sums();
                for (var c = 0; c < 3; c++)
                {
                    sums.Level1[c] += member.UnmitigatedOutside[c];
                    sums.Level2[c] += member.BeforeAbsorbsOutside[c];
                }
                var landed = member.BeforeAbsorbsOutside.Sum();
                sums.Formula += member.FormulaOutside;
                sums.Landed += landed;
                sums.BeforeAbsorbs += member.BeforeAbsorbs;
                sums.Answered += member.Answered;
                sums.Seconds += seconds;
                sums.Deaths += member.Deaths;
                var mitigation = member.Role == Role.Tank ? (member.UnmitigatedOutside.Sum() > 0 ? landed / member.UnmitigatedOutside.Sum() : 0)
                    : member.FormulaOutside > 0 ? landed / member.FormulaOutside : 0;
                sums.Fights.Add(new FightTerms(fight, mitigation, member.BeforeAbsorbs > 0 ? member.Answered / member.BeforeAbsorbs : 0, (member.OtherHeals + member.OtherAbsorbs) / seconds));
            }
        }
        var text = new StringBuilder($"{files} whole-fight files of {GamePatch.Current.Name} with a healer\n");
        text.AppendLine($"landed hits with no absorb: amount / unmitigated {absorbCheck[1] / absorbCheck[0]:F4}; with an absorb and no pool left: amount / unmitigated {absorbCheck[3] / absorbCheck[2]:F4}, "
            + $"(amount + absorbed) / unmitigated {(absorbCheck[3] + absorbCheck[4]) / absorbCheck[2]:F4}");
        text.AppendLine($"members' deaths in the boss windows: {bossDeaths:F0} in {bossWindows:F0} boss windows of {bossMs / 1000:F0} s; {bossDeaths / bossWindows:F2} a boss window, {bossDeaths / (bossMs / 1000) * 300:F2} in 300 s of boss");
        foreach (var (name, at) in new[] { new PoolLabel("no pool left", 0), new PoolLabel("a pool left", 4) })
            text.AppendLine($"absorbed hits, {name}: {poolCheck[at + 3]:N0} hits; the same member's and ability's unabsorbed rate gives {poolCheck[at]:N0}; "
                + $"amount {poolCheck[at + 1]:N0} ({poolCheck[at + 1] / poolCheck[at]:F3}), amount + absorbed {poolCheck[at + 1] + poolCheck[at + 2]:N0} "
                + $"({(poolCheck[at + 1] + poolCheck[at + 2]) / poolCheck[at]:F3}), absorbed {poolCheck[at + 2]:N0} ({poolCheck[at + 2] / poolCheck[at]:F3})");
        foreach (var ((role, hero), sums) in byHero.OrderBy(k => k.Key.Role).ThenBy(k => k.Key.Hero))
        {
            var sustain = sums.Fights.Select(f => f.Sustain).Order().ToList();
            var rate = sums.Fights.Select(f => f.Rate).ToList();
            double CoefficientOfVariation(IReadOnlyList<double> values) => values.Count < 2 || values.Average() == 0 ? 0 : Math.Sqrt(values.Sum(x => (x - values.Average()) * (x - values.Average())) / (values.Count - 1)) / values.Average();
            var shares = role == Role.Tank
                ? $"shares {sums.Level2[0] / sums.Level1[0]:F4}/{sums.Level2[1] / sums.Level1[1]:F4}/{sums.Level2[2] / sums.Level1[2]:F4} (level 1 {sums.Level1[0] / 1e6:F1} M, {sums.Level1[1] / 1e6:F1} M, {sums.Level1[2] / 1e6:F1} M)"
                : role == Role.Dps ? $"mitigation {sums.Landed / sums.Formula:F4} ({sums.Landed / 1e6:F2} M over {sums.Formula / 1e6:F2} M)" : "";
            text.AppendLine($"{role} {hero}: {sums.Fights.Count} players; {shares}; sustain {sums.Answered / sums.BeforeAbsorbs:F4} ({sums.Answered / 1e6:F2} M over {sums.BeforeAbsorbs / 1e6:F2} M), "
                + $"per file median {PatternFidelityTests.Median(sustain):F3} [{sustain[0]:F3}, {sustain[^1]:F3}] cv {CoefficientOfVariation(sustain):F3}; other sustain a second cv {CoefficientOfVariation(rate):F3}; deaths an hour {sums.Deaths / sums.Seconds * 3600:F2}");
            foreach (var terms in sums.Fights.OrderBy(f => f.Fight)) text.AppendLine($"    {terms.Fight,-28} mitigation {terms.Mitigation:F3} sustain {terms.Sustain:F3} other a second {terms.Rate:F0}");
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-model");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "party-terms.txt"), text.ToString());
    }
}
