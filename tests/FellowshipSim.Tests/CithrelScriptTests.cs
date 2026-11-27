using FellowshipSim.Core.Domain;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Dungeons.CithrelsFall;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Cithrel's script (<see cref="CithrelScript"/>) in a sim of a Cithrel's Fall fight's dungeon text
/// (<see cref="WholeFight.ToDungeonFight"/>, <see cref="DungeonReader.FromFight"/>) with <c>incoming_damage=true</c>,
/// <c>deaths=false</c> and the log's party, the log's tank the hero. Times are seconds from Cithrel's entry into combat; the
/// logs' are from Cithrel's first damage event (<c>data/research/tank-healer/wp18/cithrel.txt</c>).
/// </summary>
public class CithrelScriptTests(ITestOutputHelper output)
{
    /// <summary>Each cast of a slot of Cithrel in one fight: its time from Cithrel's entry, the ability, its members, and the phase.</summary>
    private sealed record Cast(double At, int Ability, IReadOnlyList<PartyMember> Members, int Living);

    private static string FightPath(string name) => Path.Combine(TestPaths.RepositoryRoot, "data", "fights", name);

    /// <summary>
    /// <paramref name="fights"/> sims of the whole-fight file <paramref name="file"/>: the casts of Cithrel in each, and the
    /// seconds from Cithrel's entry to its death in the dungeon text.
    /// </summary>
    private static (List<List<Cast>> Fights, double Dies) Sim(string file, int fights)
    {
        byte[] raw = File.ReadAllBytes(FightPath(file));
        using var document = WholeFight.ToDungeonFight(raw);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var cithrel = dungeon.Pulls.Single(p => p.Groups.Any(g => g.CreatureId == CithrelGameCreature.ID));
        double dies = cithrel.DiesSeconds(cithrel.Groups.Single(g => g.CreatureId == CithrelGameCreature.ID));
        var party = FightParty.Read(raw).Members;
        var tank = party.First(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank);
        var build = new CharacterBuild { Hero = tank.Hero, PrimaryStat = 200, Stamina = tank.Stamina, Armor = tank.Armor };
        var lines = PartyReader.FromFight(raw, tank.ActorId);
        var hero0 = HeroImporter.Import(build);
        var options = new FightOptions(Dungeon: dungeon)
        {
            IncomingDamage = true,
            Deaths = false,
            Party = [.. lines.Select(l => l.Resolve(hero0.Stats.TotalStamina, hero0.Stats.Armor))],
        };
        var lists = AplParser.ParseScript(DefaultActionLists.Read(tank.Hero, DefaultActionLists.Names(tank.Hero)[0])!);
        var all = new List<List<Cast>>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.FightBegun += ctx =>
            {
                var casts = new List<Cast>();
                lock (all) all.Add(casts);
                double entered = 0;
                ctx.EnemySpawned += enemy =>
                {
                    if (enemy.Name != CithrelGameCreature.NAME) return;
                    entered = ctx.CurrentTime.TotalSeconds;
                    enemy.SlotCast += (c, _, slot, members) =>
                    {
                        if (slot.AutoAttack) return;
                        casts.Add(new Cast(c.CurrentTime.TotalSeconds - entered, slot.AbilityId, [.. members], c.Party.Count(m => !m.Health.IsDead)));
                    };
                };
            };
            return hero;
        }, lists);
        sim.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), fights, degreeOfParallelism: 1, fight: options);
        return (all, dies);
    }

    /// <summary>
    /// Cithrel's casts in the whole-fight file <paramref name="file"/>: each ability's begincasts, or its casts for an ability
    /// with no cast time, in seconds from Cithrel's first damage event, auto attacks aside.
    /// </summary>
    private static List<(double At, int Ability)> Logged(string file)
    {
        using var stream = File.OpenRead(FightPath(file));
        using var doc = System.Text.Json.JsonDocument.Parse(stream);
        var root = doc.RootElement;
        var cithrel = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
            .Where(a => a.GetProperty("gameID").GetInt32() == CithrelGameCreature.ID).Select(a => a.GetProperty("id").GetInt32()).ToHashSet();
        var cast = CithrelGameCreature.Abilities.Where(s => !s.AutoAttack).GroupBy(s => s.AbilityId).ToDictionary(g => g.Key, g => g.First().CastTime > 0);
        double? engaged = null;
        var casts = new List<(double, int)>();
        foreach (var e in root.GetProperty("events").EnumerateArray())
        {
            string type = e.GetProperty("type").GetString()!;
            bool source = e.TryGetProperty("sourceID", out var s) && cithrel.Contains(s.GetInt32());
            bool target = e.TryGetProperty("targetID", out var t) && cithrel.Contains(t.GetInt32());
            double at = e.GetProperty("timestamp").GetDouble() / 1000;
            if (type == "damage" && (source || target)) engaged ??= at;
            if (!source || engaged == null || !e.TryGetProperty("abilityGameID", out var id)) continue;
            if (!cast.TryGetValue(id.GetInt32(), out bool hasCast)) continue;
            if (type == (hasCast ? "begincast" : "cast")) casts.Add((at - engaged.Value, id.GetInt32()));
        }
        return casts;
    }

    // True for a whole-fight file whose fight's enemies, at the file's start, name Cithrel's gameID.
    private static bool HasCithrel(string path)
    {
        var head = new char[16_384];
        using var reader = new StreamReader(path);
        int read = reader.ReadBlock(head, 0, head.Length);
        return new string(head, 0, read).Contains($"\"gameID\":{CithrelGameCreature.ID},\"instanceCount\"");
    }

    // The casts of an ability before a time.
    private static List<double> Before(IEnumerable<(double At, int Ability)> casts, int ability, double end) =>
        [.. casts.Where(c => c.Ability == ability && c.At < end).Select(c => c.At)];

    // The casts of an ability from a time, less that time.
    private static List<double> From(IEnumerable<(double At, int Ability)> casts, int ability, double start) =>
        [.. casts.Where(c => c.Ability == ability && c.At >= start).Select(c => c.At - start)];

    private static readonly int[] Timed =
        [CithrelScript.BreathOfAlzeracId, CithrelScript.PathToOblivionId, CithrelScript.MaelstromId, CithrelScript.BloodhuntersMarkId, CithrelScript.BloodhuntId];

    /// <summary>
    /// One whole-fight file's sim against its log: each ability's casts before both Draconic Frenzies within 1 s of the log's,
    /// and its first cast after Frenzy's begincast within 1 s of the log's from its begincast; Breath on the tank, Path to
    /// Oblivion on a member that is no tank, Maelstrom on every living member; Breath each 25 s before Frenzy and each 20 s
    /// after; Draconic Frenzy as Cithrel's health share falls to half in the sim (its health falls from full to none in a
    /// straight line to its group's dies), after the ability in progress. Returns the sim's and the log's Frenzy times and the
    /// sim's half-health time, and each cast more than 1 s from the log's.
    /// </summary>
    private (double Sim, double Log, double Half, List<string> Misses, bool AfterCompared) Check(string file, int fights)
    {
        var (sims, dies) = Sim(file, fights);
        var log = Logged(file);
        double logFrenzy = log.Single(c => c.Ability == CithrelScript.DraconicFrenzyId).At;
        double half = dies * CithrelScript.PhaseSwitchHealthShare;
        double simFrenzy = 0;
        bool afterCompared = true;
        var misses = new List<string>();
        Assert.Equal(fights, sims.Count);
        foreach (var casts in sims)
        {
            var times = casts.Select(c => (c.At, c.Ability)).ToList();
            simFrenzy = casts.Single(c => c.Ability == CithrelScript.DraconicFrenzyId).At;
            // Breath's ability, the longest: 1.5 s of cast and 2 s of end delay.
            Assert.InRange(simFrenzy, half, half + 1.5 + CithrelScript.BreathEndDelaySeconds + 0.01);
            double end = Math.Min(simFrenzy, logFrenzy);
            // A Mark with no Bloodhunt yet at Frenzy's begincast has Bloodhunt cast 4.5 s into Enraged, and its run holds the
            // other slots: the casts after Frenzy compare when the sim and the log have the same Mark.
            bool sameMark = LiveMark(times, simFrenzy) == LiveMark(log, logFrenzy);
            afterCompared &= sameMark;
            if (!sameMark) output.WriteLine($"{file}: a Mark is live at Frenzy in {(LiveMark(times, simFrenzy) ? "the sim" : "the log")} alone; the casts after Frenzy are not compared.");
            foreach (int ability in Timed)
            {
                var simBefore = Before(times, ability, end);
                var logBefore = Before(log, ability, end);
                // A cast within 1 s of the earlier Frenzy may fall on either side of it.
                Assert.InRange(Math.Abs(simBefore.Count - logBefore.Count), 0, 1);
                for (int i = 0; i < Math.Min(simBefore.Count, logBefore.Count); i++) Within(misses, file, ability, simBefore[i], logBefore[i]);
                var simAfter = From(times, ability, simFrenzy);
                var logAfter = From(log, ability, logFrenzy);
                if (sameMark && simAfter.Count > 0 && logAfter.Count > 0) Within(misses, file, ability, simAfter[0], logAfter[0], " after Frenzy");
            }
            foreach (var c in casts)
            {
                switch (c.Ability)
                {
                    case CithrelScript.BreathOfAlzeracId:
                        Assert.Equal([Role.Tank], c.Members.Select(m => m.Spec.Role));
                        break;
                    case CithrelScript.PathToOblivionId:
                        // The soak circle sits on its picked member, not the tank, and hits the others in it
                        // (EnemyAbilityTuning.PathToOblivionHitShare).
                        Assert.InRange(c.Members.Count, 1, c.Living);
                        Assert.NotEqual(Role.Tank, c.Members[0].Spec.Role);
                        break;
                    case CithrelScript.MaelstromId:
                        Assert.Equal(4, c.Living);
                        Assert.Equal(c.Living, c.Members.Count);
                        break;
                }
            }
            // Breath each 25 s in the default phase, and in Enraged each 20 s or as the ability in progress ends: the slots'
            // cooldowns, from the cast's start. The longest ability Breath waits for is Maelstrom's 2.3 s.
            var breath = Before(times, CithrelScript.BreathOfAlzeracId, simFrenzy);
            Assert.All(breath.Zip(breath.Skip(1), (a, b) => b - a), gap => Assert.Equal(25.0, gap, 6));
            var enraged = From(times, CithrelScript.BreathOfAlzeracId, simFrenzy);
            Assert.All(enraged.Zip(enraged.Skip(1), (a, b) => b - a), gap => Assert.InRange(gap, 20.0, 20.0 + CithrelScript.MaelstromEndDelaySeconds + 1e-6));
        }
        output.WriteLine($"{file}: Cithrel dies at {dies:F1} s, half health at {half:F2} s; Draconic Frenzy at {simFrenzy:F2} s in the sim, {logFrenzy:F1} s in the log");
        foreach (string miss in misses) output.WriteLine(miss);
        return (simFrenzy, logFrenzy, half, misses, afterCompared);
    }

    // True when Bloodhunter's Mark has a cast before the time with no Bloodhunt after it.
    private static bool LiveMark(IEnumerable<(double At, int Ability)> casts, double at)
    {
        var before = casts.Where(c => c.At < at).ToList();
        int mark = before.FindLastIndex(c => c.Ability == CithrelScript.BloodhuntersMarkId);
        return mark >= 0 && !before.Skip(mark).Any(c => c.Ability == CithrelScript.BloodhuntId);
    }

    // A cast of the sim more than 1 s from the log's.
    private static void Within(List<string> misses, string file, int ability, double sim, double log, string when = "")
    {
        if (Math.Abs(sim - log) > 1.0) misses.Add($"{file}: ability {ability}{when} at {sim:F2} s in the sim, {log:F2} s in the log");
    }

    [Fact]
    public void Cithrel_Casts_By_Its_Slots_And_Script_In_A_Sim_Of_Prvc4XmbdHBaVRKy_Fight_12()
    {
        const string file = "Prvc4XmbdHBaVRKy_fight12.raw.json";
        if (!File.Exists(FightPath(file)))
        {
            output.WriteLine($"No {file}.");
            return;
        }
        // The log: Breath of Al'zerac at 12.0, 37.0, 62.0, 87.1 s; Draconic Frenzy at 90.6 s.
        var log = Logged(file);
        Assert.Equal([12.0, 37.0, 62.0, 87.1], Before(log, CithrelScript.BreathOfAlzeracId, 90).Select(t => Math.Round(t, 1)));
        var (sim, logged, half, misses, after) = Check(file, 3);
        Assert.True(after);
        Assert.Empty(misses);
        Assert.Equal(90.6, logged, 1);
        // Cithrel dies 214.9 s after its entry in the dungeon text: half health at 107.45 s. The log's half health is at 90.6 s.
        Assert.Equal(107.45, half, 2);
        Assert.InRange(sim, 107.45, 111.0);
    }

    [Fact]
    public void Cithrel_Casts_By_Its_Slots_And_Script_In_A_Sim_Of_Each_Cithrels_Fall_Fight()
    {
        // Every whole-fight file with a Draconic Frenzy of Cithrel.
        var files = WholeFightFiles.All().Where(HasCithrel).Select(Path.GetFileName)
            .Where(f => Logged(f!).Any(c => c.Ability == CithrelScript.DraconicFrenzyId)).ToList();
        output.WriteLine($"{files.Count} fights with Cithrel's Draconic Frenzy.");
        var rows = files.Select(f => (File: f!, Times: Check(f!, 1))).ToList();
        foreach (var (file, (sim, log, half, _, _)) in rows) output.WriteLine($"| {file} | {log:F1} | {half:F2} | {sim:F2} |");
        Assert.Empty(rows.SelectMany(r => r.Times.Misses));
        // The fights compared after Frenzy: those whose sim and log have the same live Mark at Frenzy.
        output.WriteLine($"{rows.Count(r => r.Times.AfterCompared)} of {rows.Count} fights compared after Frenzy.");
        Assert.NotEmpty(rows);
        Assert.Contains(rows, r => r.Times.AfterCompared);
    }
}
