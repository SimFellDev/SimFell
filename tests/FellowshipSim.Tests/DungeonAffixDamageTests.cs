using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>
/// The damage of dungeon affixes on the party's members with the setting <c>incoming_damage</c>: Storm Shield's bolt, Meteor Rain,
/// Binding Ice and Blood Shards, each hit's mean raw amount as a number against its game data amount and the difficulty's damage
/// scale; and the result of a dungeon text with no <c>incoming_damage</c> as it was.
/// </summary>
public class DungeonAffixDamageTests
{
    private static readonly PartyMemberSpec[] Others =
    [
        new("tank", Role.Tank, "Helena", 400, 800), new("healer", Role.Healer, "Elarion", 400, 800), new("dps", Role.Dps, "Rime", 400, 800),
    ];

    private static MonteCarloResult Run(string affixes, int difficulty, bool incomingDamage, int iterations = 30, int seconds = 700)
    {
        var dungeon = DungeonProfile.Parse($"dungeon=Test\ndifficulty={difficulty}\ntime_limit={seconds}\naffixes={affixes}\n"
            + $"pull.1=/duration={seconds - 10}\npull.1+=/count=2,name=Trash Mob,hit_points=100000000");
        var build = JsonSerializer.Deserialize<CharacterBuild>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "gunde_character.json")))!;
        var simulator = new MonteCarloSimulator(() => HeroImporter.Import(build), AplParser.ParseScript("actions=attack"));
        return simulator.Run(SimTime.FromSeconds(seconds), iterations, firstSeed: 1, degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon) { IncomingDamage = incomingDamage, Party = Others, Deaths = false });
    }

    private static double PerHit(MonteCarloResult result, string name)
    {
        var report = result.DamageTaken!.Single(d => d.Name == name);
        return report.Unmitigated / report.Hits;
    }

    [Theory]
    [InlineData(0, 1.31)]
    [InlineData(24, 144.43)]
    public void Storms_Shield_Bolt_Is_Its_Damage_Over_The_Four_Linked_Members_Times_The_Damage_Scale(int difficulty, double scale)
    {
        Assert.Equal(1728, StormShield.BoltDamage);
        Assert.Equal(scale, DifficultyScaling.At(difficulty)!.Damage);
        var result = Run("storm_shield", difficulty, incomingDamage: true);
        Assert.Equal(1728 * scale / 4, PerHit(result, StormShield.BoltName), 1728 * scale / 4 * 0.05);
        // One bolt on each of the four members every 59 to 72 s plus the 8 s charge: the hero takes about 9 in 700 s.
        Assert.InRange(result.DamageTaken!.Single(d => d.Name == StormShield.BoltName).Hits, 7, 11);
    }

    [Fact]
    public void Meteor_Rain_Hits_Seldom_For_Its_Flat_Damage_Times_The_Damage_Scale()
    {
        Assert.Equal((650, 240), (MeteorRain.Constants.MeteorFlatDamage, MeteorRain.Constants.FragmentFlatDamage));
        Assert.Equal(0.04, MeteorRain.HitChance, 12);
        var result = Run("meteor_rain", 24, incomingDamage: true, iterations: 400);
        var report = result.DamageTaken!.Single(d => d.Name == MeteorRain.MeteorName);
        Assert.Equal(650 * 144.43, report.Unmitigated / report.Hits, 650 * 144.43 * 0.05);
        // 14 to 20 meteors a fight (40 to 55 s apart) each landing on the hero with 4%.
        Assert.InRange(report.Hits, 0.4, 1.2);
    }

    [Fact]
    public void Binding_Ice_Erupts_On_Every_Member_For_Its_Flat_Damage_Times_The_Damage_Scale()
    {
        Assert.Equal(180, BindingIce.Constants.FlatDamage);
        var result = Run("binding_ice", 24, incomingDamage: true);
        var report = result.DamageTaken!.Single(d => d.Name == BindingIce.EruptionName);
        Assert.Equal(180 * 144.43, report.Unmitigated / report.Hits, 180 * 144.43 * 0.05);
        Assert.InRange(report.Hits, 12, 20);
    }

    [Fact]
    public void Blood_Shards_Deal_Its_Share_Of_A_Dying_Enemys_Health_Without_The_Damage_Scale()
    {
        Assert.Equal(0.007, BloodShards.Constants.DamageMaxHealthFactor);
        var dungeon = DungeonProfile.Parse("dungeon=Test\ndifficulty=0\ntime_limit=100\naffixes=blood_shards\n"
            + "pull.1=/duration=30\npull.1+=/count=1,name=Trash Mob,hit_points=100000");
        var build = JsonSerializer.Deserialize<CharacterBuild>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "gunde_character.json")))!;
        var simulator = new MonteCarloSimulator(() => HeroImporter.Import(build), AplParser.ParseScript("actions=attack"));
        var result = simulator.Run(SimTime.FromSeconds(100), 200, firstSeed: 1, degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon) { IncomingDamage = true, Party = Others, Deaths = false });
        double expected = 0.007 * 100000 * 1.31;
        Assert.Equal(expected, PerHit(result, BloodShards.EruptName), expected * 0.05);
    }

    [Fact]
    public void A_Text_With_No_Incoming_Damage_And_The_New_Affixes_Has_The_Result_Of_The_Text_Without_Them()
    {
        string Json(string affixLine)
        {
            var dungeon = DungeonProfile.Parse($"dungeon=Test\ndifficulty=24\ntime_limit=300\n{affixLine}pull.1=/duration=290\npull.1+=/count=2,name=Trash Mob,hit_points=100000000\n"
                + "pull.2=/duration=60,downtime=5\npull.2+=/boss.1,name=Big Boss,hit_points=500000000");
            var build = JsonSerializer.Deserialize<CharacterBuild>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "gunde_character.json")))!;
            var simulator = new MonteCarloSimulator(() => HeroImporter.Import(build), AplParser.ParseScript("actions=attack"));
            return JsonSerializer.Serialize(simulator.Run(SimTime.FromSeconds(300), 10, firstSeed: 1, degreeOfParallelism: 1,
                fight: new FightOptions(Dungeon: dungeon)));
        }
        // The affixes with no effect on the hero.
        string json = Json("");
        Assert.Equal(json, Json("affixes=vayrs_legacy,ashas_regret,blood_shards,challenge,binding_ice,empowered_minions,meteor_rain,stone_skin,"
            + "shadow_lords_trial,ghorn_the_avalanche,eira_the_white_witch\n"));
    }
}
