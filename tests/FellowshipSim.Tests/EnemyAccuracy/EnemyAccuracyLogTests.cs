using System.Text;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// The log's side of the enemy accuracy measure (<see cref="EnemyLog"/>) on a hand-made fight file and on the whole-fight
/// files of data/fights, and the measure's run with no fight to measure.
/// </summary>
public class EnemyAccuracyLogTests
{
    [Theory]
    [InlineData("""{"type":"1"}""", 1)]
    [InlineData("""{"type":"1024"}""", 1024)]
    [InlineData("""{"type":1}""", 1)]
    [InlineData("""{"type":"NPC"}""", 0)]
    public void An_Abilitys_Master_Data_Type_Is_Read_From_Its_String(string json, int type)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(type, EnemyLog.AbilityType(new FellowshipSim.Engine.Replay.RawFightValue(document.RootElement)["type"]));
    }

    // A fight of Cithrel's Fall at difficulty 44: a Helena tank (1), a Vigour healer (2), a Rime (3) and an Ardeos (4), one
    // Blade of Cithrel (actor 10, creature 166) and the Environment (actor -1).
    private static byte[] HandMadeFight(int level = 44, string dungeon = "Cithrel's Fall")
    {
        var events = new List<string>
        {
            $$"""{"timestamp":0,"type":"dungeonstart","encounterID":7,"name":"{{dungeon}}","level":{{level}},"affixes":[]}""",
            """{"timestamp":0,"type":"combatantinfo","sourceID":1,"health":40000,"armor":1000,"stamina":500}""",
            """{"timestamp":0,"type":"combatantinfo","sourceID":2,"health":30000,"armor":500,"stamina":400}""",
            """{"timestamp":0,"type":"combatantinfo","sourceID":3,"health":30000,"armor":500,"stamina":400}""",
            """{"timestamp":0,"type":"combatantinfo","sourceID":4,"health":30000,"armor":500,"stamina":400}""",
            // Attack: three casts 2.5 s apart, a dodge among the hits.
            """{"timestamp":1000,"type":"cast","sourceID":10,"targetID":1,"abilityGameID":740,"melee":true}""",
            """{"timestamp":1000,"type":"damage","sourceID":10,"targetID":1,"abilityGameID":740,"hitType":1,"amount":600,"absorbed":100,"unmitigatedAmount":1000}""",
            """{"timestamp":3500,"type":"cast","sourceID":10,"targetID":1,"abilityGameID":740,"melee":true}""",
            """{"timestamp":3500,"type":"damage","sourceID":10,"targetID":1,"abilityGameID":740,"hitType":7,"amount":0}""",
            """{"timestamp":6000,"type":"cast","sourceID":10,"targetID":1,"abilityGameID":740,"melee":true}""",
            """{"timestamp":6000,"type":"damage","sourceID":10,"targetID":1,"abilityGameID":740,"hitType":1,"amount":700,"unmitigatedAmount":1200}""",
            // A fake cast is no cast.
            """{"timestamp":6100,"type":"cast","sourceID":10,"targetID":1,"abilityGameID":740,"fake":true}""",
            // Slicing Blades: a completed cast hitting the tank and the healer at once and a DPS hero 150 ms later.
            """{"timestamp":7000,"type":"begincast","sourceID":10,"targetID":-1,"abilityGameID":737}""",
            """{"timestamp":8500,"type":"cast","sourceID":10,"targetID":-1,"abilityGameID":737}""",
            """{"timestamp":8500,"type":"damage","sourceID":10,"targetID":1,"abilityGameID":737,"hitType":1,"amount":1500,"unmitigatedAmount":2000}""",
            """{"timestamp":8550,"type":"damage","sourceID":10,"targetID":2,"abilityGameID":737,"hitType":1,"amount":2200,"unmitigatedAmount":2200}""",
            """{"timestamp":8650,"type":"damage","sourceID":10,"targetID":3,"abilityGameID":737,"hitType":1,"amount":1800,"unmitigatedAmount":1800}""",
            // Rime interrupts a cast 0.5 s in; a begincast with no cast before the next begincast is stopped.
            """{"timestamp":10000,"type":"begincast","sourceID":10,"targetID":-1,"abilityGameID":737}""",
            """{"timestamp":10500,"type":"interrupt","sourceID":3,"targetID":10,"abilityGameID":1226,"extraAbilityGameID":737}""",
            """{"timestamp":12000,"type":"begincast","sourceID":10,"targetID":-1,"abilityGameID":737}""",
            """{"timestamp":13000,"type":"begincast","sourceID":10,"targetID":-1,"abilityGameID":737}""",
            """{"timestamp":14500,"type":"cast","sourceID":10,"targetID":-1,"abilityGameID":737}""",
            // A periodic hit of the Environment.
            """{"timestamp":15000,"type":"damage","sourceID":-1,"targetID":4,"abilityGameID":1946,"hitType":1,"tick":true,"amount":500,"unmitigatedAmount":500}""",
            """{"timestamp":20000,"type":"death","sourceID":3,"targetID":10,"abilityGameID":0}""",
        };
        string json = $$"""
            {"report_code":"HandMade","report_start_time":0,
             "fight":{"id":1,"startTime":0,"endTime":30000,"name":"{{dungeon}}","friendlyPlayers":[1,2,3,4],"enemyNPCs":[{"id":10,"gameID":166}]},
             "master_data":{"actors":[
               {"id":-1,"gameID":0,"name":"Environment","type":"NPC","subType":"NPC"},
               {"id":1,"gameID":1000000,"name":"Tanky","type":"Player","subType":"Helena"},
               {"id":2,"gameID":1000001,"name":"Healy","type":"Player","subType":"Vigour"},
               {"id":3,"gameID":1000002,"name":"Frosty","type":"Player","subType":"Rime"},
               {"id":4,"gameID":1000003,"name":"Fiery","type":"Player","subType":"Ardeos"},
               {"id":10,"gameID":166,"name":"Blade of Cithrel","type":"NPC","subType":"NPC"}],
              "abilities":[{"gameID":740,"name":"Attack","type":1},{"gameID":737,"name":"Slicing Blades","type":1},{"gameID":1946,"name":"Storm Shield: Lightning Strike","type":1024}]},
             "events":[{{string.Join(",\n", events)}}]}
            """;
        return Encoding.UTF8.GetBytes(json);
    }

    [Fact]
    public void The_Logs_Side_Of_A_Hand_Made_Fight_Has_Each_Column_As_A_Number()
    {
        var log = EnemyLog.Read(HandMadeFight());
        Assert.Equal("Cithrel's Fall", log.Dungeon);
        Assert.Equal(44, log.Level);
        Assert.Equal(30, log.Side.Seconds);
        Assert.Equal([Role.Tank, Role.Healer, Role.Dps, Role.Dps], log.Members.Select(m => m.Role));

        var blade = log.Side.Creatures[166];
        Assert.Equal(19, blade.Seconds, 9);

        var attack = blade.Abilities[740];
        Assert.True(attack.HasSlot);
        Assert.Equal(EnemyDamageClass.PhysicalAutoAttack, attack.Class);
        Assert.Equal(3, attack.Casts);
        Assert.Equal(3 / 19.0 * 60, EnemyAccuracyReport.CastsPerMinute(attack, blade.Seconds), 9);
        Assert.Equal([0.0], attack.FirstCasts);
        Assert.Equal([2.5, 2.5], attack.Intervals);
        Assert.Equal(0, attack.Begun);
        Assert.Equal(3, attack.Hits);
        Assert.Equal([3L, 0L, 0L], attack.RoleHits);
        Assert.Equal([1000.0, 1200.0], attack.DirectHits);
        Assert.Equal(1200, EnemyAccuracyReport.Hit(attack));
        // The dodge counts the median hit: 1000 + 1200 + 1200.
        Assert.Equal(3400, attack.Unmitigated);
        Assert.Equal(1400, attack.Taken);
        Assert.Equal(1.0, EnemyAccuracyReport.MembersACast(attack));

        var blades = blade.Abilities[737];
        Assert.Equal("Slicing Blades", blades.Name);
        Assert.Equal(2, blades.Casts);
        Assert.Equal([7.5], blades.FirstCasts);
        Assert.Equal([6.0], blades.Intervals);
        Assert.Equal(4, blades.Begun);
        Assert.Equal(2, blades.Stopped);
        Assert.Equal(0.5, EnemyAccuracyReport.StoppedShare(blades));
        Assert.Equal(1, blades.DpsStopped);
        Assert.Equal(0.5, EnemyAccuracyReport.DpsStoppedShare(blades));
        Assert.Equal([0.5], blades.DpsStopSeconds);
        Assert.Equal(1.5, EnemyAccuracyReport.MembersACast(blades));
        Assert.Equal(1 / 3.0, EnemyAccuracyReport.RoleShare(blades, Role.Tank), 9);
        Assert.Equal(1 / 3.0, EnemyAccuracyReport.RoleShare(blades, Role.Healer), 9);
        Assert.Equal(1 / 3.0, EnemyAccuracyReport.RoleShare(blades, Role.Dps), 9);
        Assert.Equal(2000, EnemyAccuracyReport.Hit(blades));
        Assert.Equal(6000, blades.Unmitigated);

        var lightning = log.Side.Creatures[0].Abilities[1946];
        Assert.False(lightning.HasSlot);
        Assert.Equal(EnemyDamageClass.Magic, lightning.Class);
        Assert.Empty(lightning.DirectHits);
        Assert.Equal([500.0], lightning.PeriodicHits);
        Assert.Equal(500, EnemyAccuracyReport.Hit(lightning));
        Assert.Equal(0, lightning.HitCasts);
        Assert.Equal(0, log.Side.Creatures[0].Seconds);

        // Shares of the fight's unmitigated damage, 3400 + 6000 + 500.
        var rows = EnemyAccuracyReport.Rows([new EnemyAccuracyFight("HandMade_fight1", 44, "Helena", log, new EnemySideTally(), new HashSet<int> { 166 })]);
        Assert.Equal(3400 / 9900.0, rows.Single(r => r.AbilityId == 740).LogShare, 9);
        Assert.Equal(6000 / 9900.0, rows.Single(r => r.AbilityId == 737).LogShare, 9);
        Assert.False(rows.Single(r => r.AbilityId == 1946).InSim);
    }

    [Fact]
    public void The_Logs_Side_Of_1cAfr4DvZKzMqV76_Fight_10_Has_The_Hits_Totals_And_Roles_Of_Its_Top_15_Abilities()
    {
        string? path = WholeFightFiles.All().FirstOrDefault(p => Path.GetFileName(p) == "1cAfr4DvZKzMqV76_fight10.raw.json");
        if (path == null) return;
        var log = EnemyLog.Read(File.ReadAllBytes(path));
        Assert.Equal("Ruins of Regath", log.Dungeon);
        // taken_1cAfr.txt (log-research/taken.cs): log ID, hits, amount + absorbed, and the hits on the tank, the healer and the DPS heroes.
        (int Id, int Hits, double Taken, int Tank, int Healer, int Dps)[] expected =
        [
            (2172, 996, 6_173_803, 249, 251, 496), (2171, 44, 1_335_641, 44, 0, 0), (2174, 16, 903_001, 15, 0, 1),
            (2197, 84, 863_481, 0, 35, 49), (2196, 364, 830_100, 364, 0, 0), (2184, 160, 758_321, 158, 0, 2),
            (2312, 70, 740_688, 20, 11, 39), (1003047, 45, 685_580, 45, 0, 0), (2212, 5109, 517_334, 1577, 751, 2781),
            (2190, 171, 501_944, 170, 0, 1), (2170, 120, 324_699, 120, 0, 0), (805, 177, 265_412, 176, 1, 0),
            (2178, 10, 263_141, 2, 5, 3), (2158, 50, 221_645, 50, 0, 0), (2192, 5, 184_261, 1, 0, 4),
        ];
        foreach (var (id, hits, taken, tank, healer, dps) in expected)
        {
            var row = log.ByLogId[id];
            Assert.Equal((id, hits, taken, tank, healer, dps),
                (id, (int)row.Hits, Math.Round(row.Taken), (int)row.RoleHits[(int)Role.Tank], (int)row.RoleHits[(int)Role.Healer], (int)row.RoleHits[(int)Role.Dps]));
        }
        Assert.Equal(expected.Select(e => e.Id), log.ByLogId.OrderByDescending(r => r.Value.Taken).Take(15).Select(r => r.Key));
        Assert.Equal(15_400_211, Math.Round(log.ByLogId.Values.Sum(r => r.Taken)));
    }

    [Fact]
    public void The_Cithrels_Fall_File_Has_The_Raging_Ice_Elementals_Attack_Each_2_5_s_And_Slicing_Blades_Each_26_6_To_27_1_s()
    {
        var fights = WholeFightFiles.All()
            .Select(p => (Path: p, Raw: File.ReadAllBytes(p)))
            .Where(f => EnemyAccuracyMeasure.DungeonStart(f.Raw, out string name, out _) && name == "Cithrel's Fall")
            .Select(f => EnemyLog.Read(f.Raw))
            .Select(log => new EnemyAccuracyFight("fight", log.Level, "", log, new EnemySideTally(), new HashSet<int> { 160, 166 }))
            .ToList();
        if (fights.Count == 0) return;
        Assert.Equal(10, fights.Count);
        var rows = EnemyAccuracyReport.Rows(fights);
        var attack = rows.Single(r => r.CreatureId == 160 && r.AbilityId == 722).Log;
        // At the file's 0.1 s: the median is 2.506 s.
        Assert.Equal(2.5, Math.Round(EnemyLog.Median(attack.Intervals), 1));
        var blades = rows.Single(r => r.CreatureId == 166 && r.AbilityId == 737).Log;
        Assert.InRange(EnemyLog.Median(blades.Intervals), 26.6, 27.1);

        string text = EnemyAccuracyReport.Format("Cithrel's Fall", "test", 0, 1, fights, []);
        Assert.Contains(text.Split('\n'), l => l.Contains("Attack (722)") && l.Contains(" log ") && l.Contains($"{EnemyLog.Median(attack.Intervals):F1} ["));
        Assert.Contains(text.Split('\n'), l => l.Contains("Slicing Blades (737)") && l.Contains(" log ") && l.Contains($"{EnemyLog.Median(blades.Intervals):F1} ["));
    }

    [Fact]
    public void The_Measure_With_No_Dungeon_Or_A_Dungeon_Of_No_Fight_Writes_Nothing()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"enemy-accuracy-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            string fight = Path.Combine(folder, "HandMade_fight1.raw.json");
            File.WriteAllBytes(fight, HandMadeFight());
            string level82 = Path.Combine(folder, "HandMade_fight2.raw.json");
            File.WriteAllBytes(level82, HandMadeFight(level: 82, dungeon: "Wyrmheart"));
            string accuracy = Path.Combine(folder, "accuracy");
            Assert.Null(EnemyAccuracyMeasure.Run(null, "test", 1, 1, [fight, level82], accuracy, _ => { }));
            Assert.Null(EnemyAccuracyMeasure.Run("", "test", 1, 1, [fight, level82], accuracy, _ => { }));
            Assert.Null(EnemyAccuracyMeasure.Run("Silken Hollow", "test", 1, 1, [fight, level82], accuracy, _ => { }));
            // Wyrmheart's one fight has a dungeonstart level of 82, which DifficultyScaling has no level of: it is left out.
            var lines = new List<string>();
            Assert.Null(EnemyAccuracyMeasure.Run("Wyrmheart", "test", 1, 1, [fight, level82], accuracy, lines.Add));
            Assert.Contains(lines, l => l.Contains("HandMade_fight2") && l.Contains("level 82"));
            Assert.False(Directory.Exists(accuracy));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_Fights_Sim_Runs_On_8_Threads_At_Most()
    {
        Assert.Equal(8, EnemyAccuracyMeasure.Threads(16));
        Assert.Equal(8, EnemyAccuracyMeasure.Threads(8));
        Assert.Equal(4, EnemyAccuracyMeasure.Threads(4));
        Assert.Equal(1, EnemyAccuracyMeasure.Threads(0));
    }

    [Fact]
    public void A_Sub_Ability_Is_The_Row_Of_The_Slot_That_Casts_It()
    {
        // Xurath's Searing Fissure: cast as 2176, hits as 2312 (its passive slot, triggeredBy 2176); Icewyrm Sentinel's
        // Shattering Barrier 734 grants 733.
        Assert.Equal(2176, EnemySlotMap.RowOf(XurathFistOfTheWardenGameCreature.ID, 2312));
        Assert.Equal(2176, EnemySlotMap.RowOf(XurathFistOfTheWardenGameCreature.ID, 2176));
        Assert.Equal(734, EnemySlotMap.RowOf(IcewyrmSentinelGameCreature.ID, 733));
        Assert.Equal(2212, EnemySlotMap.RowOf(WildBloomGameCreature.ID, 2212));
    }
}
