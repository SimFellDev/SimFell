using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

/// <summary>
/// A tank member's effects on the enemies in a healer's sim (<see cref="TankMemberEffects"/>): Al'zerac's Shackle's Slow
/// share on the auto attacks, Meiko's Enfeebled on the hits, and the tank's interrupts. The values are numbers.
/// </summary>
public class TankMemberEffectsTests
{
    private const int Shackle = 152;

    private static readonly DifficultyLevel Level47 = DifficultyScaling.WithDifficulty(47)!;

    private static readonly CreatureTargetRule ThreatRule = new() { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.Threat };

    // A hit of 1 × Strength 120, preset FlatTrue: no spread and no difficulty scale.
    private static readonly CreatureAbilityHit FlatHit = new()
    {
        EffectId = 1, Name = "Hit", Coefficient = 1, Attribute = CreatureAttribute.Strength, School = DamageSchool.Physical, CalculationPreset = "FlatTrue",
    };

    private static CreatureAbilitySlot Slot(int id, double cooldown, double castTime = 0, bool autoAttack = false) => new()
    {
        AbilityId = id, AbilityName = $"Ability {id}", PhaseTag = EnemyActions.DefaultCombatPhase, PhaseName = "Default Combat", Priority = 1,
        Cooldown = SlotTimer.Of(cooldown), CastTime = castTime, CastInterruptible = castTime > 0 ? true : null, AutoAttack = autoAttack,
        Target = ThreatRule, Hits = [FlatHit],
    };

    private static CodexCreature Creature(params CreatureAbilitySlot[] slots) =>
        new(9001, "Test Creature", null, 1000, 0, 0, 120, 120, 120, 0, 0, [], [], [], () => slots);

    // A fight of hero with a tank member of tankHero and weapon, and one enemy of creature.
    private static (SimulationContext Ctx, EnemyTarget Enemy) Fight(CodexCreature creature, string hero, string tankHero, int weapon, int seed = 1)
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = hero, Stamina = 500 })) { Deaths = false };
        ctx.SeedRolls(seed);
        ctx.MakeParty([new("Tanky", Role.Tank, tankHero, 500, 900, TankMemberShares.For(tankHero), weapon), new("Elly", Role.Dps, "Elarion", 450, 300)]);
        var enemy = ctx.AddEnemy(1, 1, "Test");
        ctx.Player.CurrentTarget = enemy;
        ctx.StartEnemyActions(enemy, creature, Level47);
        return (ctx, enemy);
    }

    [Fact]
    public void The_Measured_Effects_Are_Their_Numbers()
    {
        Assert.Equal(new TankMemberEffect(1 - 0.4 * 0.5397, 1, 0.1908, 1.17, 12, 1 - (1 - (1 - 0.5 * 0.35)) * 0.3751,
            1 - (1 - 0.8) * 0.0563), TankMemberEffects.For("Helena", Shackle));
        Assert.Equal(new TankMemberEffect(1 - 0.4 * 0.5910, 1 - 0.1 * 0.8615, 0.1948, 1.23, 12), TankMemberEffects.For("meiko", Shackle));
        Assert.Equal(new TankMemberEffect(1 - 0.4 * 0.5827, 1, 0.1923, 1.20, 12), TankMemberEffects.For("Xavian", Shackle));
        Assert.Equal(new TankMemberEffect(1, 1 - 0.1 * 0.8615, 0.1948, 1.23, 12), TankMemberEffects.For("Meiko", 0));
        Assert.Equal(0.78412, TankMemberEffects.For("Helena", Shackle)!.EnemyAttackSpeed, 5);
        Assert.Equal(0.91385, TankMemberEffects.For("Meiko", 0)!.EnemyDamageScale, 5);
        Assert.Null(TankMemberEffects.For("Vigour", Shackle));
    }

    [Fact]
    public void A_Tank_Member_With_Shackle_Slows_The_Auto_Attack_By_Its_Share()
    {
        var creature = Creature(Slot(1, 2.5, autoAttack: true));
        List<double> Casts(string hero, string tank, int weapon)
        {
            var (ctx, enemy) = Fight(creature, hero, tank, weapon);
            var casts = new List<double>();
            enemy.SlotCastDone += (c, _, _) => casts.Add(c.CurrentTime.TotalSeconds);
            ctx.RunUntil(SimTime.FromSeconds(10));
            return casts;
        }

        static IEnumerable<double> Intervals(List<double> casts) => casts.Zip(casts.Skip(1), (a, b) => Math.Round(b - a, 2));
        // 2.5 / 0.78412 = 3.188 s.
        Assert.All(Intervals(Casts("Vigour", "Helena", Shackle)), i => Assert.Equal(3.19, i));
        // No Shackle, or a sim whose members take no damage (a DPS hero's): each 2.5 s.
        Assert.All(Intervals(Casts("Vigour", "Helena", 0)), i => Assert.Equal(2.5, i));
        Assert.All(Intervals(Casts("Rime", "Helena", Shackle)), i => Assert.Equal(2.5, i));
        Assert.Equal(2, Intervals(Casts("Vigour", "Helena", Shackle)).Count());
    }

    [Fact]
    public void A_Dead_Tank_Member_Has_No_Effect_On_The_Enemies()
    {
        var (ctx, enemy) = Fight(Creature(Slot(1, 2.5, autoAttack: true)), "Vigour", "Helena", Shackle);
        ctx.Kill(ctx.Party.First(m => m.Spec.Name == "Tanky"));
        var casts = new List<double>();
        enemy.SlotCastDone += (c, _, _) => casts.Add(c.CurrentTime.TotalSeconds);
        ctx.RunUntil(SimTime.FromSeconds(10));

        Assert.Null(ctx.LivingTankMemberEffects());
        Assert.All(casts.Zip(casts.Skip(1), (a, b) => Math.Round(b - a, 2)), i => Assert.Equal(2.5, i));
    }

    [Fact]
    public void The_Slow_Time_Share_Of_A_Share_Of_Slowed_Casts()
    {
        // Half the casts under Slow: 0.6 s = 1 − s, s = 0.625.
        Assert.Equal(0.625, EnemyAccuracy.EnemyHeroComparison.SlowTimeShare(0.5), 9);
        Assert.Equal(0, EnemyAccuracy.EnemyHeroComparison.SlowTimeShare(0), 9);
        Assert.Equal(1, EnemyAccuracy.EnemyHeroComparison.SlowTimeShare(1), 9);
    }

    [Fact]
    public void The_Logs_Unmitigated_Damage_Counts_An_Avoided_Hit_At_Its_Abilitys_Mean_Landed_Hit()
    {
        var taken = new LoggedUnmitigatedTaken();
        foreach (string e in new[]
        {
            """{"unmitigatedAmount":1000}""", """{"unmitigatedAmount":1200}""", """{"hitType":7}""", """{"unmitigatedAmount":500}""",
        })
        {
            using var doc = System.Text.Json.JsonDocument.Parse(e);
            taken.Add(e.Contains("500") ? "Ada" : "Gwen", 5, doc.RootElement.Clone());
        }
        var perSecond = taken.PerSecond(10);
        Assert.Equal((2200 + 1100) / 10.0, perSecond["Gwen"], 9);
        Assert.Equal(50, perSecond["Ada"], 9);
    }

    [Fact]
    public void A_Meiko_Member_Scales_The_Enemys_Hits_By_Its_Enfeebled_Share()
    {
        var creature = Creature(Slot(1, 2.5, autoAttack: true));
        double Raw(string hero, string tank)
        {
            var (ctx, enemy) = Fight(creature, hero, tank, 0);
            var raws = new List<double>();
            enemy.SlotHit += (_, _, _, _, _, raw) => raws.Add(raw);
            ctx.RunUntil(SimTime.FromSeconds(10));
            return raws.First();
        }

        Assert.Equal(120 * 0.91385, Raw("Vigour", "Meiko"), 6);
        Assert.Equal(120, Raw("Vigour", "Xavian"), 6);
        Assert.Equal(120, Raw("Rime", "Meiko"), 6);
    }

    [Fact]
    public void A_Tank_Member_Interrupts_Its_Share_Of_Interruptible_Casts_At_Its_Seconds()
    {
        // A cooldown of 20 s. An interrupted cast recasts 4 s later (no interrupt cooldown of its slot), inside the member's
        // 12 s cooldown, so that cast is never interrupted: 0.1908 / 1.1908 = 0.160 of the casts begun.
        var (ctx, enemy) = Fight(Creature(Slot(1, 20, castTime: 3)), "Vigour", "Helena", 0);
        int begun = 0;
        var stops = new List<double>();
        enemy.SlotCast += (_, _, _, _) => begun++;
        enemy.CastChanged += (c, e) =>
        {
            if (!e.IsCasting && c.CurrentTime < e.CastEnd) stops.Add((c.CurrentTime - e.CastStart).TotalSeconds);
        };
        ctx.RunUntil(SimTime.FromSeconds(20_000));

        Assert.True(begun > 800, $"{begun} casts");
        Assert.InRange(stops.Count / (double)begun, 0.14, 0.18);
        Assert.All(stops, s => Assert.Equal(1.17, s, 6));
    }

    [Fact]
    public void A_Tank_Members_Interrupts_Are_Its_Interrupts_Cooldown_Apart()
    {
        // A cast each 1 s after the last ends: the member could interrupt one every few seconds without its cooldown.
        var (ctx, enemy) = Fight(Creature(Slot(1, 1, castTime: 3)), "Vigour", "Helena", 0);
        var stops = new List<double>();
        enemy.CastChanged += (c, e) =>
        {
            if (!e.IsCasting && c.CurrentTime < e.CastEnd) stops.Add(c.CurrentTime.TotalSeconds);
        };
        ctx.RunUntil(SimTime.FromSeconds(5_000));

        Assert.True(stops.Count > 50, $"{stops.Count} stops");
        Assert.All(stops.Zip(stops.Skip(1), (a, b) => b - a), gap => Assert.True(gap >= 12 - 1e-6, $"{gap} s"));
    }

    [Fact]
    public void The_Weapon_Key_Round_Trips_Through_Its_Text()
    {
        var line = PartyMemberLine.Parse("Gwen,role=tank,hero=Helena,weapon=alzeracs_shackle");
        Assert.Equal(Shackle, line.WeaponAbilityId);
        // The name of the weapon a .simc profile's weapon line writes for ability 152.
        Assert.Equal("party_member=Gwen,role=tank,hero=Helena,weapon=darkfrost_arms", line.Format());
        Assert.Equal(line, PartyMemberLine.Parse(line.Format()["party_member=".Length..]));
        Assert.Equal(Shackle, line.Resolve(500, 900).WeaponAbilityId);
        Assert.Equal(PartyMemberLine.WeaponKey, SimProfile.PartyKeys[^1]);

        var healer = Assert.Throws<FormatException>(() => PartyMemberLine.Parse("Tom,role=healer,weapon=alzeracs_shackle"));
        Assert.Equal(PartyMemberLine.WeaponRoleProblem, healer.Message);
        Assert.Throws<FormatException>(() => PartyMemberLine.Parse("Gwen,role=tank,weapon=no_such_weapon"));
    }
}
