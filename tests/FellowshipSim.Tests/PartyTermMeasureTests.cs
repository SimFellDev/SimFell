using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The terms of a party member other than the hero in a healer's sim, over every whole-fight file of the patch with a healer
/// (<see cref="PartyLevels"/>, the healer as the simulated player, <see cref="MemberDamageTakenAuras.All"/> as the
/// excluded auras):
/// <list type="bullet">
/// <item>A tank member's mitigation share of each class: level 2 over level 1 of the hits outside the excluded auras, an
/// avoided hit at its counted amount in level 1 and at 0 in level 2.</item>
/// <item>A DPS member's mitigation: level 2 over the damage-taken formula's amount of the landed hits outside the excluded
/// auras (<see cref="MemberLevels.FormulaOutside"/>).</item>
/// <item>Each member's sustain: level 3 over level 2, every hit; and the same heals and absorbs a second.</item>
/// </list>
/// Each value comes with its per-file values. <c>PARTY_TERMS=1</c> runs it; the text goes to
/// data/research/tank-healer/pattern-model/party-terms.txt.
/// </summary>
public class PartyTermMeasureTests(ITestOutputHelper output)
{
    private sealed class Sums
    {
        public readonly double[] L1 = new double[3], L2 = new double[3];
        public double Formula, Landed, BeforeAbsorbs, Answered, Seconds, Deaths;
        public readonly List<(string Fight, double Mitigation, double Sustain, double Rate)> Fights = [];
    }

    [Fact]
    public void A_Party_Members_Terms_Over_The_Patch()
    {
        if (Environment.GetEnvironmentVariable("PARTY_TERMS") != "1") return;
        var byHero = new Dictionary<(Role, string), Sums>();
        double[] absorbCheck = new double[5];
        double[] poolCheck = new double[8];
        double bossWindows = 0, bossDeaths = 0, bossMs = 0;
        int files = 0;
        foreach (string path in WholeFightFiles.All())
        {
            byte[] raw = File.ReadAllBytes(path);
            using (var summary = WholeFight.ToDungeonFight(raw))
            {
                var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
                if (!GamePatch.Current.Covers(start, null)) continue;
            }
            var party = FightParty.Read(raw);
            var healer = party.Members.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Healer);
            if (healer == null) continue;
            files++;
            string fight = Path.GetFileName(path)[..^".raw.json".Length];
            var (members, seconds) = PartyLevels.Read(raw, healer.ActorId, MemberDamageTakenAuras.All);
            // The members' deaths in the boss windows.
            var windows = PatternReader.BossWindows(raw);
            var ids = party.Members.Select(m => m.ActorId).ToHashSet();
            bossWindows += windows.Count;
            bossMs += windows.Sum(w => w.End - w.Start);
            var head = RawFightHead.Read(raw);
            RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
            {
                double at = e.Timestamp;
                if (e.Type == RawEventType.Death && e.TargetId is { } t && ids.Contains(t) && windows.Any(w => at >= w.Start && at <= w.End)) bossDeaths++;
            });
            // Each member's and ability's landed hits with no absorb against those with an absorb, no pool left and a pool left.
            foreach (var g in PatternReader.Hits(raw).Where(h => !h.Avoided).GroupBy(h => (h.Target, h.Ability)))
            {
                var none = g.Where(h => h.Absorbed <= 0).ToList();
                double u0 = none.Sum(h => h.Unmitigated);
                if (u0 <= 0) continue;
                double rate = none.Sum(h => h.Amount) / u0;
                foreach (var (hits, at) in new[] { (g.Where(h => h.Absorbed > 0 && h.AbsorbLeft <= 0), 0), (g.Where(h => h.Absorbed > 0 && h.AbsorbLeft > 0), 4) })
                {
                    foreach (var h in hits)
                    {
                        poolCheck[at] += h.Unmitigated * rate;
                        poolCheck[at + 1] += h.Amount;
                        poolCheck[at + 2] += h.Absorbed;
                        poolCheck[at + 3] += 1;
                    }
                }
            }
            foreach (var m in members)
            {
                absorbCheck[0] += m.Unabsorbed[0];
                absorbCheck[1] += m.Unabsorbed[1];
                absorbCheck[2] += m.AbsorbedSpent[0];
                absorbCheck[3] += m.AbsorbedSpent[1];
                absorbCheck[4] += m.AbsorbedSpent[2];
                var key = (m.Role, m.Hero);
                if (!byHero.TryGetValue(key, out var s)) byHero[key] = s = new Sums();
                for (int c = 0; c < 3; c++)
                {
                    s.L1[c] += m.UnmitigatedOutside[c];
                    s.L2[c] += m.BeforeAbsorbsOutside[c];
                }
                double landed = m.BeforeAbsorbsOutside.Sum();
                s.Formula += m.FormulaOutside;
                s.Landed += landed;
                s.BeforeAbsorbs += m.BeforeAbsorbs;
                s.Answered += m.Answered;
                s.Seconds += seconds;
                s.Deaths += m.Deaths;
                double mitigation = m.Role == Role.Tank ? (m.UnmitigatedOutside.Sum() > 0 ? landed / m.UnmitigatedOutside.Sum() : 0)
                    : m.FormulaOutside > 0 ? landed / m.FormulaOutside : 0;
                s.Fights.Add((fight, mitigation, m.BeforeAbsorbs > 0 ? m.Answered / m.BeforeAbsorbs : 0, (m.OtherHeals + m.OtherAbsorbs) / seconds));
            }
        }
        var text = new StringBuilder($"{files} whole-fight files of {GamePatch.Current.Name} with a healer\n");
        text.AppendLine($"landed hits with no absorb: amount / unmitigated {absorbCheck[1] / absorbCheck[0]:F4}; with an absorb and no pool left: amount / unmitigated {absorbCheck[3] / absorbCheck[2]:F4}, "
            + $"(amount + absorbed) / unmitigated {(absorbCheck[3] + absorbCheck[4]) / absorbCheck[2]:F4}");
        text.AppendLine($"members' deaths in the boss windows: {bossDeaths:F0} in {bossWindows:F0} boss windows of {bossMs / 1000:F0} s; {bossDeaths / bossWindows:F2} a boss window, {bossDeaths / (bossMs / 1000) * 300:F2} in 300 s of boss");
        foreach (var (name, at) in new[] { ("no pool left", 0), ("a pool left", 4) })
            text.AppendLine($"absorbed hits, {name}: {poolCheck[at + 3]:N0} hits; the same member's and ability's unabsorbed rate gives {poolCheck[at]:N0}; "
                + $"amount {poolCheck[at + 1]:N0} ({poolCheck[at + 1] / poolCheck[at]:F3}), amount + absorbed {poolCheck[at + 1] + poolCheck[at + 2]:N0} "
                + $"({(poolCheck[at + 1] + poolCheck[at + 2]) / poolCheck[at]:F3}), absorbed {poolCheck[at + 2]:N0} ({poolCheck[at + 2] / poolCheck[at]:F3})");
        foreach (var ((role, hero), s) in byHero.OrderBy(k => k.Key.Item1).ThenBy(k => k.Key.Item2))
        {
            var sustain = s.Fights.Select(f => f.Sustain).Order().ToList();
            var rate = s.Fights.Select(f => f.Rate).ToList();
            double Cv(IReadOnlyList<double> v) => v.Count < 2 || v.Average() == 0 ? 0 : Math.Sqrt(v.Sum(x => (x - v.Average()) * (x - v.Average())) / (v.Count - 1)) / v.Average();
            string shares = role == Role.Tank
                ? $"shares {s.L2[0] / s.L1[0]:F4}/{s.L2[1] / s.L1[1]:F4}/{s.L2[2] / s.L1[2]:F4} (level 1 {s.L1[0] / 1e6:F1} M, {s.L1[1] / 1e6:F1} M, {s.L1[2] / 1e6:F1} M)"
                : role == Role.Dps ? $"mitigation {s.Landed / s.Formula:F4} ({s.Landed / 1e6:F2} M over {s.Formula / 1e6:F2} M)" : "";
            text.AppendLine($"{role} {hero}: {s.Fights.Count} players; {shares}; sustain {s.Answered / s.BeforeAbsorbs:F4} ({s.Answered / 1e6:F2} M over {s.BeforeAbsorbs / 1e6:F2} M), "
                + $"per file median {PatternFidelityTests.Median(sustain):F3} [{sustain[0]:F3}, {sustain[^1]:F3}] cv {Cv(sustain):F3}; other sustain a second cv {Cv(rate):F3}; deaths an hour {s.Deaths / s.Seconds * 3600:F2}");
            foreach (var (f, mit, sus, r) in s.Fights.OrderBy(f => f.Fight)) text.AppendLine($"    {f,-28} mitigation {mit:F3} sustain {sus:F3} other a second {r:F0}");
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-model");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "party-terms.txt"), text.ToString());
    }
}
