using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class DungeonReaderTests
{
    private const int CithrelsFall = CithrelsFallGameDungeon.DungeonId;
    private const int Koros = 169, Orb = 286;
    private const int PackActor = 10, KorosActor = 12, OrbActor = 13, MysteryActor = 14;

    private static readonly Func<GameCreature> NewKoros = () => new AncientKorosGameCreature(), NewOrb = () => new AnomalousOrbGameCreature();

    private static readonly GameDungeon Dungeon =GameDungeon.ById(CithrelsFall)!;

    private readonly record struct PackSample(CodexPlacement[] Placements, int Creature);

    private readonly record struct PackedPlacement(CodexPlacement Placement, int PackIndex);

    private readonly record struct PackCreatureKey(int PackIndex, int CreatureId);

    private static readonly PackSample Pack = FindPack();

    private static PackSample FindPack()
    {
        var packOf = DungeonPacks.Of(Dungeon.Placements);
        var pack = Dungeon.Placements.Select((placement, index) => new PackedPlacement(placement, packOf[index]))
            .Where(x => x.Placement.Patrol == null && GameCreatures.ById(x.Placement.CreatureId)?.Rank != CreatureRank.Boss)
            .GroupBy(x => new PackCreatureKey(x.PackIndex, x.Placement.CreatureId))
            .First(g => g.Count() >= 2);
        return new PackSample(pack.Select(x => x.Placement).Take(2).ToArray(), pack.Key.CreatureId);
    }

    private static CodexPlacement KorosPlacement => Dungeon.Placements.Single(p => p.CreatureId == Koros);

    private static string Contact(int actor, int instance, double firstMs, CodexPlacement at, double lastMs, double offset = 0) =>
        Contact(actor, instance, firstMs, at.PositionY + offset, at.PositionX, lastMs);

    private static string Contact(int actor, int instance, double firstMs, double positionX, double positionY, double lastMs) =>
        string.Create(CultureInfo.InvariantCulture,
            $$"""{ "id": {{actor}}, "instance": {{instance}}, "first": {{firstMs}}, "x": {{positionX}}, "y": {{positionY}}, "last": {{lastMs}} }""");

    private static string Death(int actor, int instance, int gameId, string name, double timestampMs) => string.Create(CultureInfo.InvariantCulture,
        $$"""{ "id": {{actor}}, "instance": {{instance}}, "gameID": {{gameId}}, "name": "{{name}}", "timestamp": {{timestampMs}} }""");

    private static string Fight(string contacts, string deaths, string affixes = "", int difficultyLevel = 50, int? gameMode = 5) => $$"""
        {
          "report_code": "abc",
          "fight": {
            "id": 7, "name": "Cithrel's Fall", "startTime": 100000, "endTime": 400000, "difficulty": 10, "difficultyLevel": {{difficultyLevel}},{{(gameMode is { } mode ? $"\"gameMode\": {mode}," : "")}}
            "gameZone": { "id": {{CithrelsFall}}, "name": "Cithrel's Fall" },
            "enemyNPCs": [ { "id": {{PackActor}}, "gameID": {{Pack.Creature}} }, { "id": {{KorosActor}}, "gameID": {{Koros}} },
                           { "id": {{OrbActor}}, "gameID": {{Orb}} }, { "id": {{MysteryActor}}, "gameID": 999999 } ]
          },
          {{(affixes.Length > 0 ? $"\"affixes\": [{affixes}]," : "")}}
          "contact_player": { "id": 3, "name": "Arck", "hero": "Xavian" },
          "enemy_contacts": [ {{contacts}} ],
          "enemy_deaths": [ {{deaths}} ]
        }
        """;

    private static readonly string Contacts = string.Join(", ",
        Contact(PackActor, 1, 110000, Pack.Placements[0], 140000),
        Contact(PackActor, 2, 111000, Pack.Placements[1], 150000),
        Contact(KorosActor, 1, 180000, KorosPlacement, 300000),
        Contact(OrbActor, 1, 200000, 0, 0, 230000),
        Contact(OrbActor, 2, 201500, 0, 0, 230000),
        Contact(MysteryActor, 1, 145000, 0, 0, 149000));

    private static readonly string Deaths = string.Join(", ",
        Death(PackActor, 1, Pack.Creature, "Pack 1", 140000),
        Death(PackActor, 2, Pack.Creature, "Pack 2", 150000),
        Death(MysteryActor, 1, 999999, "Mystery", 149000),
        Death(20, 1, Pack.Creature, "Sibling of Earth 1", 141000),
        Death(OrbActor, 1, Orb, "Anomalous Orb 1", 230000),
        Death(OrbActor, 2, Orb, "Anomalous Orb 2", 230000),
        Death(KorosActor, 1, Koros, "Ancient Koros", 300000));

    private static DungeonProfile Read(string contacts, string deaths, string affixes = "")
    {
        using var document = JsonDocument.Parse(Fight(contacts, deaths, affixes));
        return DungeonReader.FromFight(document.RootElement);
    }

    private static EnemyGroup Line(int count, CodexCreature creature, double firstSeen = 0, double? dies = null) =>
        new(count, creature.Name, creature.SpiritPoints, creature.Id == AnomalousOrbGameCreature.ID, Math.Round(creature.BaseHealth, 2),
            FirstSeenSeconds: firstSeen, DiesSeconds: dies, CreatureId: creature.Id);

    private static DungeonProfile ReadLevel(int difficultyLevel, int? gameMode)
    {
        using var document = JsonDocument.Parse(Fight(Contacts, Deaths, difficultyLevel: difficultyLevel, gameMode: gameMode));
        return DungeonReader.FromFight(document.RootElement);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(20, 5)]
    [InlineData(1, 6)]
    [InlineData(27, 6)]
    [InlineData(50, null)]
    public void A_Fights_Difficulty_Level_Is_Its_Eternal_Level(int level, int? gameMode) =>
        Assert.Equal(level, ReadLevel(level, gameMode).Difficulty);

    [Theory]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(1, 4)]
    [InlineData(1, null)]
    [InlineData(51, 5)]
    [InlineData(82, null)]
    public void A_Fight_Of_No_Eternal_Level_Gives_The_Problem(int level, int? gameMode)
    {
        var exception = Assert.Throws<ArgumentException>(() => ReadLevel(level, gameMode));
        Assert.Equal($"The run's difficulty level {level} is no Eternal level.", exception.Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(47)]
    [InlineData(51)]
    [InlineData(82)]
    public void A_Fight_Of_An_Earlier_Patch_Gives_The_Problem(int level)
    {
        var exception = Assert.Throws<ArgumentException>(() => ReadLevel(level, 0));
        Assert.Contains("before patch", exception.Message);
        Assert.Contains($"difficulty level {level} ", exception.Message);
    }

    [Fact]
    public void A_Pack_Met_At_Its_Placements_Is_One_Pull_Until_Its_Last_Death()
    {
        var dungeon = Read(Contacts, Deaths);
        Assert.Null(dungeon.Problem());
        Assert.Equal(dungeon.Format(), DungeonProfile.Parse(dungeon.Format()).Format());
        Assert.Equal("Cithrel's Fall", dungeon.Name);
        Assert.Equal(50, dungeon.Difficulty);
        var creature = GameCreatures.ById(Pack.Creature)!;
        var pack = dungeon.Pull("1")!;
        Assert.Equal([Line(1, creature, dies: 30), Line(1, creature, firstSeen: 1)], pack.Groups);
        Assert.Equal(40, pack.DurationSeconds);
        Assert.Equal("2 " + creature.Name + ", 0:10 in the log", pack.Comment);
        Assert.Equal(30, dungeon.Pull("2")!.DowntimeSeconds);
        Assert.Equal(120, dungeon.Pull("2")!.DurationSeconds);
        Assert.True(dungeon.Pull("2")!.Final);
        Assert.Equal("Ancient Koros, 1:20 in the log", dungeon.Pull("2")!.Comment);
        Assert.Equal("From FellowshipLogs report abc, fight 7 (5:00), with Arck's damage events.\nEnemies without game data: Mystery.", dungeon.Comment);
    }

    [Fact]
    public void The_Import_Writes_The_Affixes_The_Engine_Models_And_Each_Orb_As_A_Priority_Target()
    {
        var dungeon = Read(Contacts, Deaths, "4, 6, 24, 25, 16, 22, 99");
        Assert.Equal(["vayrs_legacy", "ashas_regret", "anomalous_orbs", "storm_shield", "ultimatum", "eira_the_white_witch"], dungeon.Affixes);
        Assert.Contains("\naffixes=vayrs_legacy,ashas_regret,anomalous_orbs,storm_shield,ultimatum,eira_the_white_witch\n", dungeon.Format());
        var orbs = Assert.Single(dungeon.Pull("3")!.Groups);
        Assert.True(orbs.Priority);
        Assert.Contains($"name=Anomalous Orb,creature={AnomalousOrbGameCreature.ID},spirit_points=0,priority=1,", dungeon.Format());
        Assert.All(dungeon.Pulls.Where(p => p.Name != "3").SelectMany(p => p.Groups), g => Assert.False(g.Priority));
        Assert.Empty(Read(Contacts, Deaths).Affixes);
        Assert.Empty(Read(Contacts, Deaths, "99").Affixes);
    }

    [Fact]
    public void Spawns_Of_A_Creature_Met_Together_Are_One_Pull_Taken_In_At_Their_Offset()
    {
        var dungeon = Read(Contacts, Deaths);
        Assert.Equal(["1", "2", "3"], dungeon.Pulls.Select(p => p.Name));
        var orbs = dungeon.Pull("3")!;
        Assert.Equal(2, Assert.Single(orbs.Groups).Count);
        Assert.Equal(GameCreatures.ById(Orb)!.Name, orbs.Groups[0].Name);
        Assert.Equal(30, orbs.DurationSeconds);
        Assert.Equal(new PullJoin("3", OffsetMs: 20_000), dungeon.Pull("2")!.Join);
        Assert.Null(orbs.Groups[0].DiesSeconds);
        Assert.Equal(Line(1, GameCreatures.ById(Koros)!) with { Boss = true }, Assert.Single(dungeon.Pull("2")!.Groups));
    }

    [Fact]
    public void Enemies_Of_One_Creature_Within_Two_Seconds_Of_Each_Other_Are_One_Line_With_Their_Mean_Times()
    {
        var contacts = string.Join(", ",
            Contact(KorosActor, 1, 180000, KorosPlacement, 300000),
            Contact(OrbActor, 1, 200000, 0, 0, 230000),
            Contact(OrbActor, 2, 200600, 0, 0, 231200),
            Contact(OrbActor, 3, 203000, 0, 0, 240000));
        var deaths = string.Join(", ",
            Death(OrbActor, 1, Orb, "Anomalous Orb 1", 230000),
            Death(OrbActor, 2, Orb, "Anomalous Orb 2", 231200),
            Death(OrbActor, 3, Orb, "Anomalous Orb 3", 240000),
            Death(KorosActor, 1, Koros, "Ancient Koros", 300000));
        var dungeon = Read(contacts, deaths);
        Assert.Null(dungeon.Problem());
        Assert.Equal(dungeon.Format(), DungeonProfile.Parse(dungeon.Format()).Format());
        var orb = GameCreatures.ById(Orb)!;
        var orbs = dungeon.Pull("2")!;
        Assert.Equal(40, orbs.DurationSeconds);
        Assert.Equal([Line(2, orb, firstSeen: 0.3, dies: 30.6), Line(1, orb, firstSeen: 3)], orbs.Groups);
        Assert.Equal("3 " + orb.Name + ", 1:40 in the log", orbs.Comment);
        Assert.Equal(97.6, orbs.EnemySeconds, 9);
        Assert.Contains(",first_seen=0.3,dies=30.6", dungeon.Format());
    }

    [Fact]
    public void An_Enemy_With_One_Contact_And_No_Death_Is_In_Combat_For_A_Tenth_Of_A_Second()
    {
        var contacts = string.Join(", ",
            Contact(KorosActor, 1, 180000, KorosPlacement, 300000),
            Contact(OrbActor, 1, 200000, 0, 0, 200000));
        var dungeon = Read(contacts, Death(KorosActor, 1, Koros, "Ancient Koros", 300000));
        Assert.Null(dungeon.Problem());
        var orbs = dungeon.Pull("2")!;
        Assert.Equal(0.1, orbs.DurationSeconds);
        Assert.Equal([Line(1, GameCreatures.ById(Orb)!)], orbs.Groups);
    }

    [Fact]
    public void An_Enemy_Met_Away_From_Its_Placement_Joins_The_Pack_Opened_Before_It()
    {
        var contacts = string.Join(", ",
            Contact(PackActor, 1, 110000, Pack.Placements[0], 140000),
            Contact(PackActor, 2, 120000, Pack.Placements[1], 150000, offset: 6000),
            Contact(KorosActor, 1, 180000, KorosPlacement, 300000));
        var dungeon = Read(contacts, Deaths);
        Assert.Equal(2, dungeon.Pull("1")!.EnemyCount);
        Assert.Equal(2, dungeon.Pulls.Count);
    }

    [Fact]
    public void An_Enemy_Dying_Without_Contact_Is_In_The_Pull_In_Combat_At_Its_Death()
    {
        var contacts = string.Join(", ",
            Contact(PackActor, 1, 110000, Pack.Placements[0], 140000),
            Contact(KorosActor, 1, 180000, KorosPlacement, 300000));
        var dungeon = Read(contacts, Deaths);
        Assert.Equal(2, dungeon.Pull("1")!.EnemyCount);
        Assert.Equal(40, dungeon.Pull("1")!.DurationSeconds);
        var creature = GameCreatures.ById(Pack.Creature)!;
        Assert.Equal([Line(1, creature, dies: 30), Line(1, creature)], dungeon.Pull("1")!.Groups);
    }

    [Fact]
    public void An_Enemy_Dying_Without_Contact_Before_Its_Pulls_Last_Death_Has_Its_Own_Death()
    {
        var contacts = string.Join(", ",
            Contact(PackActor, 1, 110000, Pack.Placements[0], 140000),
            Contact(KorosActor, 1, 180000, KorosPlacement, 300000));
        var deaths = string.Join(", ",
            Death(PackActor, 1, Pack.Creature, "Pack 1", 140000),
            Death(PackActor, 2, Pack.Creature, "Pack 2", 125000),
            Death(KorosActor, 1, Koros, "Ancient Koros", 300000));
        var dungeon = Read(contacts, deaths);
        Assert.Null(dungeon.Problem());
        var creature = GameCreatures.ById(Pack.Creature)!;
        Assert.Equal(30, dungeon.Pull("1")!.DurationSeconds);
        Assert.Equal([Line(1, creature, dies: 15), Line(1, creature)], dungeon.Pull("1")!.Groups);
    }

    [Fact]
    public void A_Fight_Without_Contacts_Has_No_Dungeon()
    {
        using var document = JsonDocument.Parse(Fight("", Deaths));
        Assert.Throws<ArgumentException>(() => DungeonReader.FromFight(document.RootElement));
    }

    [Fact]
    public void A_Patrol_Is_One_Pack_And_Placements_Apart_Are_Two()
    {
        CodexPlacement[] placements =
        [
            new(Koros, NewKoros, 0, 0, null), new(Koros, NewKoros, DungeonPacks.Spacing, 0, null),
            new(Koros, NewKoros, 3 * DungeonPacks.Spacing, 0, null),
            new(Orb, NewOrb, 10_000, 0, 4), new(Orb, NewOrb, 20_000, 0, 4),
        ];
        Assert.Equal([0, 0, 1, 2, 2], DungeonPacks.Of(placements));
    }

    [Theory]
    [InlineData("Cithrel's Fall", "Cithrels Fall")]
    [InlineData("'?'", "Imported dungeon")]
    public void An_Imported_Dungeon_Name_Is_A_File_Name(string name, string expected) =>
        Assert.Equal(expected, FellowshipSim.UI.Services.ActionListStore.ValidName(name, "Imported dungeon"));
}
