using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>
/// The enemy health and damage scales of dungeon affixes with the setting <c>incoming_damage</c> (Challenge, Ultimatum, Stone
/// Skin, Empowered Minions) and of the implicit Holy Trinity modifier, as numbers; and the dungeon texts with
/// no <c>incoming_damage</c> that a new affix leaves as they are.
/// </summary>
public class DungeonAffixScaleTests
{
    private const double TrashHealth = 100000, BossHealth = 500000;

    private const string Pulls = "pull.1=/duration=60\npull.1+=/count=1,name=Trash Mob,hit_points=100000\n"
        + "pull.2=/duration=60,downtime=5\npull.2+=/boss.1,name=Big Boss,hit_points=500000";

    private static DungeonProfile Dungeon(string affixes) =>
        DungeonProfile.Parse($"dungeon=Test\ndifficulty=0\ntime_limit=600\n{(affixes.Length > 0 ? $"affixes={affixes}\n" : "")}{Pulls}");

    private static Hero NewHero() => HeroImporter.Import(JsonSerializer.Deserialize<CharacterBuild>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "gunde_character.json")))!);

    /// <summary>The enemies a fight of <paramref name="dungeon"/> met, by name, with the hero's hits on them; and the hero's hit ability and time list.</summary>
    private static (Dictionary<string, EnemyTarget> Enemies, List<(double Time, int Ability, double Amount)> Hits) Fight(DungeonProfile dungeon,
        bool incomingDamage, IReadOnlyList<PartyMemberSpec>? party = null)
    {
        var enemies = new Dictionary<string, EnemyTarget>();
        var hits = new List<(double, int, double)>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = NewHero();
            hero.OnDamageDealt += (in DamageContext hit) =>
            {
                if (hit.Target is not { } target) return;
                enemies.TryAdd(target.Name, target);
                hits.Add((hit.Timestamp.TotalSeconds, hit.AbilityId, hit.Amount));
            };
            return hero;
        }, AplParser.ParseScript("actions=attack"));
        simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations: 1, firstSeed: 1, degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon) { IncomingDamage = incomingDamage, Party = party ?? [] });
        return (enemies, hits);
    }

    private static readonly double Now = 1.0;

    [Fact]
    public void Challenge_Scales_A_Non_Boss_Enemys_Health_And_Damage_By_One_Point_One()
    {
        Assert.Equal((10, 1.1, 1.1), (Challenge.AffixId, Challenge.HealthScale, Challenge.DamageScale));
        var (enemies, _) = Fight(Dungeon("challenge"), incomingDamage: true);
        var trash = enemies["Trash Mob"];
        double health = DifficultyScaling.Base.Health;
        Assert.Equal(TrashHealth * health * 1.1, trash.MaxHealth, 3);
        Assert.Equal(1.1, trash.DamageScale(SimTime.FromSeconds(Now)), 9);
        // A boss has neither.
        Assert.Equal(BossHealth * health, enemies["Big Boss"].MaxHealth, 3);
        Assert.Equal(1.0, enemies["Big Boss"].DamageScale(SimTime.FromSeconds(Now)), 9);
    }

    [Fact]
    public void Ultimatum_Scales_A_Bosss_Health_By_One_Point_One_And_Damage_By_One_Point_Oh_Five()
    {
        Assert.Equal((1.1, 1.05), (Ultimatum.BossHealthScale, Ultimatum.BossDamageScale));
        var (enemies, _) = Fight(Dungeon("ultimatum"), incomingDamage: true);
        double health = DifficultyScaling.Base.Health;
        Assert.Equal(BossHealth * health * 1.1, enemies["Big Boss"].MaxHealth, 3);
        Assert.Equal(1.05, enemies["Big Boss"].DamageScale(SimTime.FromSeconds(Now)), 9);
        Assert.Equal(TrashHealth * health, enemies["Trash Mob"].MaxHealth, 3);
        Assert.Equal(1.0, enemies["Trash Mob"].DamageScale(SimTime.FromSeconds(Now)), 9);
    }

    [Fact]
    public void Stone_Skin_Adds_Thirty_Percent_To_A_Non_Boss_Enemys_Health()
    {
        Assert.Equal((15, 0.3), (StoneSkin.AffixId, StoneSkin.MaxHealthMultiplier));
        var (enemies, _) = Fight(Dungeon("stone_skin"), incomingDamage: true);
        double health = DifficultyScaling.Base.Health;
        Assert.Equal(TrashHealth * health * 1.3, enemies["Trash Mob"].MaxHealth, 3);
        Assert.Equal(BossHealth * health, enemies["Big Boss"].MaxHealth, 3);
        Assert.Equal(1.0, enemies["Trash Mob"].DamageScale(SimTime.FromSeconds(Now)), 9);
    }

    [Fact]
    public void An_Empowered_Enemy_Has_Double_The_Health_And_One_Point_Five_Times_The_Damage()
    {
        Assert.Equal((12, 1.0, 1.5), (EmpoweredMinions.AffixId, EmpoweredMinions.MaxHealthMultiplier, EmpoweredMinions.OutgoingDamageScale));
        var enemy = new EnemyTarget(1) { MaxHealth = 1000 };
        EmpoweredMinions.Empower(enemy, incomingDamage: false);
        Assert.Equal((1000.0, 1.0), (enemy.MaxHealth, enemy.DamageScale(SimTime.Zero)));
        EmpoweredMinions.Empower(enemy, incomingDamage: true);
        Assert.Equal((2000.0, 1.5), (enemy.MaxHealth, enemy.DamageScale(SimTime.Zero)));
    }

    [Fact]
    public void The_Scales_Stack_Across_Affixes_And_Apply_To_Every_Enemy_Of_The_Party_Roles()
    {
        var (enemies, _) = Fight(Dungeon("challenge,stone_skin,ultimatum"), incomingDamage: true);
        double health = DifficultyScaling.Base.Health;
        Assert.Equal(TrashHealth * health * 1.1 * 1.3, enemies["Trash Mob"].MaxHealth, 3);
        Assert.Equal(BossHealth * health * 1.1, enemies["Big Boss"].MaxHealth, 3);
    }

    private static PartyMemberSpec Member(string name, Role role, string hero) => new(name, role, hero, 400, 800);

    [Fact]
    public void The_Holy_Trinity_Modifier_Scales_Enemy_Health_By_Tanks_And_Damage_By_Dps_Heroes_In_A_Party_Of_Four()
    {
        // The hero (Gunde, a DPS hero) with three more members.
        (string Name, double Health, double Damage, PartyMemberSpec[] Others)[] cases =
        [
            ("standard", 1.0, 1.0, [Member("t", Role.Tank, "Helena"), Member("h", Role.Healer, "Elarion"), Member("d", Role.Dps, "Rime")]),
            ("two tanks", 0.9, 1.1, [Member("t", Role.Tank, "Helena"), Member("t2", Role.Tank, "Xavian"), Member("h", Role.Healer, "Elarion")]),
            ("no tank", 1.2, 0.85, [Member("h", Role.Healer, "Elarion"), Member("d", Role.Dps, "Rime"), Member("d2", Role.Dps, "Ardeos")]),
        ];
        double health = DifficultyScaling.Base.Health;
        foreach (var (name, healthScale, damageScale, others) in cases)
        {
            var (enemies, _) = Fight(Dungeon(""), incomingDamage: true, others);
            Assert.True(Math.Abs(enemies["Trash Mob"].MaxHealth - TrashHealth * health * healthScale) < 1e-6, name);
            Assert.True(Math.Abs(enemies["Big Boss"].MaxHealth - BossHealth * health * healthScale) < 1e-6, name);
            double scale = enemies["Trash Mob"].DamageScale(SimTime.FromSeconds(Now));
            // Gunde counts as a DPS hero: standard 2 DPS (1.0), two tanks 1 DPS (1.1), no tank 3 DPS (0.85).
            Assert.True(Math.Abs(scale - damageScale) < 1e-9, $"{name}: {scale}");
        }
    }

    [Fact]
    public void A_Party_Of_Fewer_Than_Four_Has_No_Holy_Trinity_Scale_And_Neither_Has_A_Fight_Without_Incoming_Damage()
    {
        var (alone, _) = Fight(Dungeon(""), incomingDamage: true);
        Assert.Equal(TrashHealth * DifficultyScaling.Base.Health, alone["Trash Mob"].MaxHealth, 6);
        var noTank = new[] { Member("h", Role.Healer, "Elarion"), Member("d", Role.Dps, "Rime"), Member("d2", Role.Dps, "Ardeos") };
        var (off, _) = Fight(Dungeon("challenge,stone_skin,ultimatum"), incomingDamage: false, noTank);
        Assert.Equal(TrashHealth * DifficultyScaling.Base.Health, off["Trash Mob"].MaxHealth, 6);
        Assert.Equal(1.0, off["Trash Mob"].DamageScale(SimTime.FromSeconds(Now)));
    }

    [Fact]
    public void The_Table_Rows_Of_The_Holy_Trinity_Modifier_Are_The_Game_Data()
    {
        Assert.Equal([1.2, 1.0, 0.9, 0.75, 0.65], [PartyScaling.EnemyHealthModifierLevel0Multiplier, PartyScaling.EnemyHealthModifierLevel1Multiplier,
            PartyScaling.EnemyHealthModifierLevel2Multiplier, PartyScaling.EnemyHealthModifierLevel3Multiplier, PartyScaling.EnemyHealthModifierLevel4Multiplier]);
        Assert.Equal([1.25, 1.1, 1.0, 0.85, 0.65], [PartyScaling.EnemyPrimaryStatModifierLevel0Multiplier, PartyScaling.EnemyPrimaryStatModifierLevel1Multiplier,
            PartyScaling.EnemyPrimaryStatModifierLevel2Multiplier, PartyScaling.EnemyPrimaryStatModifierLevel3Multiplier, PartyScaling.EnemyPrimaryStatModifierLevel4Multiplier]);
    }

    [Fact]
    public void Affixes_Of_No_Effect_On_The_Party_Leave_A_Text_With_No_Incoming_Damage_As_It_Was()
    {
        string[] keys = ["vayrs_legacy", "ashas_regret", "challenge", "stone_skin", "empowered_minions", "shadow_lords_trial",
            "ghorn_the_avalanche", "eira_the_white_witch"];
        var plain = Fight(Dungeon(""), incomingDamage: false);
        var with = Fight(Dungeon(string.Join(',', keys)), incomingDamage: false);
        Assert.Equal(plain.Hits, with.Hits);
        Assert.Equal(plain.Enemies.Select(e => (e.Key, e.Value.MaxHealth)), with.Enemies.Select(e => (e.Key, e.Value.MaxHealth)));
    }
}
