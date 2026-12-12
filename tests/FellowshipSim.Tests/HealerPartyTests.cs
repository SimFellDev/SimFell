using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class HealerPartyTests
{
    private static readonly DamageTakenShares Shares = new(0.1, 0.2, 0.3);

    private readonly record struct HealerFightSetup(SimulationContext Ctx, EnemyTarget Enemy);

    private readonly record struct PullLook(double At, double TankShare, bool ArcherDead);

    private readonly record struct RevivalLook(double At, bool AllAlive, bool AllFull, double Spirit);

    private static HealerFightSetup HealerFight()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Vigour" }));
        ctx.MakeParty([new("Tanky", Role.Tank, "Xavian", 500, 900, Shares), new("Archer", Role.Dps, "Elarion", 450, 539)]);
        return new HealerFightSetup(ctx, ctx.AddEnemy(1, 1, "Imp", maxHealth: 1_000_000));
    }

    private static IncomingHit Hit(EnemyTarget enemy, EffectCalculationPreset preset, DamageSchool school, double amount) =>
        new(enemy, 5, "Strike", amount, school, preset.Flags);

    [Fact]
    public void The_Damage_Taken_Key_Round_Trips_Through_Its_Text()
    {
        var line = PartyMemberLine.Parse("Gwen,role=tank,hero=Helena,damage_taken=0.05/0.125/0.3");

        Assert.Equal(new DamageTakenShares(0.05, 0.125, 0.3), line.DamageTaken);
        Assert.Equal("party_member=Gwen\nrole=tank\nhero=Helena\ndamage_taken=0.05/0.125/0.3\n", line.Format());
        Assert.Equal([PartyMemberLine.DamageTakenKey, PartyMemberLine.SustainKey], PartyMemberLine.Keys.TakeLast(2));
        var sustained = PartyMemberLine.Parse("Gwen,role=tank,sustain=0.5");
        Assert.Equal("party_member=Gwen\nrole=tank\nsustain=0.5\n", sustained.Format());

        var text = "rime=\"d\"\nincoming_damage=false\nparty_member=Gwen\nhero=Xavian\ndamage_taken=0/0.5/1\n";
        Assert.Empty(SimProfile.Problems(text));
        var profile = SimProfile.Parse(text);
        Assert.Equal(new DamageTakenShares(0, 0.5, 1), profile.Settings.Party!.Single().DamageTaken);
        Assert.Contains("party_member=Gwen\nhero=Xavian\ndamage_taken=0/0.5/1\n", profile.Format());
        Assert.Equal(profile.Settings.Party, SimProfile.Parse(profile.Format()).Settings.Party);
    }

    [Fact]
    public void A_Tank_Members_Default_Shares_Are_Its_Heros()
    {
        Assert.Equal(TankMemberShares.Helena, PartyMemberLine.Parse("T,role=tank").Resolve(1000, 800).DamageTaken);
        Assert.Equal(TankMemberShares.Xavian, PartyMemberLine.Parse("T,hero=Xavian").Resolve(1000, 800).DamageTaken);
        Assert.Equal(TankMemberShares.Meiko, PartyMemberLine.Parse("T,hero=Meiko").Resolve(1000, 800).DamageTaken);
        Assert.Equal(Shares, PartyMemberLine.Parse("T,hero=Meiko,damage_taken=0.1/0.2/0.3").Resolve(1000, 800).DamageTaken);
        Assert.Null(PartyMemberLine.Parse("H,role=healer").Resolve(1000, 800).DamageTaken);
        Assert.All(GameHeroData.Heroes.Where(h => h.Role == Role.Tank), h => Assert.NotNull(TankMemberShares.For(h.Name)));
        Assert.Equal(new DamageTakenShares(0.1006, 0.1405, 0.3328), TankMemberShares.Helena);
        Assert.Equal(new DamageTakenShares(0.0766, 0.1534, 0.2376), TankMemberShares.Meiko);
        Assert.Equal(new DamageTakenShares(0.0702, 0.1942, 0.2711), TankMemberShares.Xavian);
    }

    [Theory]
    [InlineData("party_member=H,role=healer,damage_taken=0.1/0.2/0.3", PartyMemberLine.DamageTakenRoleProblem)]
    [InlineData("party_member=H,hero=Rime,damage_taken=0.1/0.2/0.3", PartyMemberLine.DamageTakenRoleProblem)]
    [InlineData("party_member=T,role=tank,damage_taken=0.1/0.2", "is not three shares")]
    [InlineData("party_member=T,role=tank,damage_taken=0.1/-0.2/0.3", "is below 0")]
    [InlineData("party_member=T,role=tank,damage_taken=0.1/x/0.3", "is not a number")]
    public void A_Bad_Damage_Taken_Key_Is_A_Problem_Of_Its_Line(string line, string problem)
    {
        var problems = SimProfile.Problems($"rime=\"d\"\n{line}\n");

        Assert.Contains(problem, Assert.Single(problems).Problem);
    }

    [Fact]
    public void A_Tank_Members_Hit_Is_Its_Raw_Amount_Times_The_Share_Of_Its_Class()
    {
        var (ctx, enemy) = HealerFight();
        var tank = ctx.Party[1];

        var auto = ctx.DealDamageTo(tank, Hit(enemy, EffectCalculationPresets.EnemyPhysicalAutoAttack, DamageSchool.Physical, 1000));
        var physical = ctx.DealDamageTo(tank, Hit(enemy, EffectCalculationPresets.EnemyPhysicalDirect, DamageSchool.Physical, 1000));
        var area = ctx.DealDamageTo(tank, Hit(enemy, EffectCalculationPresets.EnemyPhysicalArea, DamageSchool.Physical, 1000));
        var magic = ctx.DealDamageTo(tank, Hit(enemy, EffectCalculationPresets.EnemyMagicalDirect, DamageSchool.Magic, 1000));

        Assert.Equal([100.0, 200.0, 200.0, 300.0], new[] { auto, physical, area, magic }.Select(t => Math.Round(t.Amount, 9)));
        Assert.All(new[] { auto, physical, area, magic }, t =>
        {
            Assert.Equal(1000.0, t.Unmitigated);
            Assert.Equal(IncomingHitOutcome.Hit, t.Outcome);
        });
        Assert.Equal(900, auto.Mitigated, 9);
        Assert.Equal(tank.Health.Max - 800, tank.Health.Current, 9);
        Assert.Equal(DamageTakenClass.PhysicalAutoAttack, DamageTakenShares.ClassOf(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags));
        Assert.Equal(DamageTakenClass.Physical, DamageTakenShares.ClassOf(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalOT.Flags));
        Assert.Equal(DamageTakenClass.Magic, DamageTakenShares.ClassOf(DamageSchool.Magic, EffectCalculationPresets.EnemyMagicalArea.Flags));
    }

    [Fact]
    public void Another_Members_Hit_Goes_Through_The_Formula_With_Its_Armor()
    {
        var (ctx, enemy) = HealerFight();
        var archer = ctx.Party[2];

        var area = ctx.DealDamageTo(archer, Hit(enemy, EffectCalculationPresets.EnemyPhysicalArea, DamageSchool.Physical, 1000));
        var magic = ctx.DealDamageTo(archer, Hit(enemy, EffectCalculationPresets.EnemyMagicalDirect, DamageSchool.Magic, 1000));

        Assert.Null(archer.TankShares);
        Assert.Equal(DamageTakenFormula.ArmorMultiplier(539) * 1000, area.Amount, 9);
        Assert.Equal(708, Math.Round(area.Amount));
        Assert.Equal(1000, magic.Amount, 9);
        Assert.Null(ctx.HeroMember.TankShares);
    }

    [Fact]
    public void A_Tank_Member_Takes_The_Heros_Damage_Reduction_Aura_And_Absorb()
    {
        var (ctx, enemy) = HealerFight();
        var tank = ctx.Party[1];
        tank.Actor.Auras.Apply(Core.Customization.CommonAbilities.Sanctuary.Buff, ctx.CurrentTime);

        var reduced = ctx.DealDamageTo(tank, Hit(enemy, EffectCalculationPresets.EnemyMagicalDirect, DamageSchool.Magic, 1000));
        ctx.ApplyAbsorb(tank, ctx.Player, 77, 100, 10, 1.0);
        var absorbed = ctx.DealDamageTo(tank, Hit(enemy, EffectCalculationPresets.EnemyMagicalDirect, DamageSchool.Magic, 1000));

        Assert.Equal(255, reduced.Amount, 9);
        Assert.Equal(155.0, Math.Round(absorbed.Amount, 9));
        Assert.Equal(100.0, absorbed.Absorbed);
        Assert.Equal(1000, absorbed.Unmitigated, 9);
    }

    private static MonteCarloResult HealerDungeon(string pulls, Action<SimulationContext> schedule, IReadOnlyList<PartyMemberSpec> party,
        double startingSpirit = 0, int iterations = 1)
    {
        var dungeon = DungeonProfile.Parse($"dungeon=Test\ndifficulty=1\ntime_limit=600\n{pulls}");
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(new CharacterBuild { Hero = "Vigour" });
            hero.FightBegun += ctx => schedule(ctx);
            return hero;
        }, AplParser.ParseScript("actions=variable,name=idle,value=1"));
        var options = new FightOptions(Dungeon: dungeon, StartingSpirit: startingSpirit) { Party = party, IncomingDamage = true, Pattern = DamagePattern.None };
        return sim.Run(SimTime.FromSeconds(600), iterations: iterations, degreeOfParallelism: 1, fight: options);
    }

    private static readonly PartyMemberSpec[] Party =
        [new("Tanky", Role.Tank, "Helena", 600, 700, new DamageTakenShares(0, 0, 0)), new("Archer", Role.Dps, "Elarion", 450, 300)];

    [Fact]
    public void A_Pull_After_Downtime_Starts_With_The_Party_Alive_At_Full_Health_And_A_Chained_Pull_Keeps_It()
    {
        var seen = new List<PullLook>();
        HealerDungeon(
            "pull.1=/duration=30\npull.1+=/count=1,name=Imp,hit_points=1000\n"
            + "pull.2=/duration=30,downtime=20\npull.2+=/count=1,name=Imp,hit_points=1000\n"
            + "pull.3=/duration=30,chain_with=2\npull.3+=/count=1,name=Imp,hit_points=1000",
            ctx =>
            {
                void Look(double at) => ctx.ScheduleAt(SimTime.FromSeconds(at), c => seen.Add(new PullLook(at, c.Party[1].Health.Share, c.Party[2].Health.IsDead)));
                void Hurt(double at) => ctx.ScheduleAt(SimTime.FromSeconds(at), c =>
                {
                    c.Party[1].Health.Lose(c.Party[1].Health.Max / 2, c);
                    c.Kill(c.Party[2]);
                });
                Hurt(10);
                Look(49);
                Look(51);
                Hurt(70);
                Look(85);
            }, Party);

        Assert.Equal([new PullLook(49.0, 0.5, true), new PullLook(51.0, 1.0, false), new PullLook(85.0, 0.5, true)], seen.Select(s => s with { TankShare = Math.Round(s.TankShare, 9) }));
    }

    [Fact]
    public void With_Every_Member_Dead_The_Party_Revives_At_Full_Health_Eight_Seconds_Later()
    {
        var seen = new List<RevivalLook>();
        var result = HealerDungeon(
            "pull.1=/duration=100\npull.1+=/count=1,name=Barbarous Lasher,creature=128,hit_points=1000000",
            ctx =>
            {
                ctx.ScheduleAt(SimTime.FromSeconds(20), c =>
                {
                    foreach (var member in c.Party) c.Kill(member);
                });
                foreach (var at in new[] { 27.999, 28.001 })
                {
                    ctx.ScheduleAt(SimTime.FromSeconds(at), c => seen.Add(new RevivalLook(at, c.Party.All(m => !m.Health.IsDead),
                        c.Party.All(m => m.Health.Current == m.Health.Max), c.Player.ResourceAmount(Hero.SpiritPoints))));
                }
            }, Party, startingSpirit: 40);

        Assert.Equal(8, PartyRevival.Seconds);
        Assert.Equal(0.75, PartyRevival.SpiritShare);
        Assert.False(seen[0].AllAlive);
        Assert.False(seen[0].AllFull);
        Assert.True(seen[1].AllAlive);
        Assert.True(seen[1].AllFull);
        Assert.True(seen[0].Spirit > 40);
        Assert.Equal(seen[0].Spirit * 0.75, seen[1].Spirit, 0.05);
        Assert.Equal(1, result.PartyDeaths!.FightsWithEveryMemberDead);
    }
}
