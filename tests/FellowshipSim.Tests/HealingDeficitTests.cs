using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class HealingDeficitTests
{
    private const string TankName = "Tanky";
    private const string ArcherName = "Archer";
    private const double FightSeconds = 10;

    private static readonly SimTime Duration = SimTime.FromSeconds(FightSeconds);
    private static readonly AuraDef Mark = AuraDef.Effect("Mark", 999_001, 60);

    private sealed class FixedLanding(IOutcomeSource inner, double share) : OutcomeSourceDecorator(inner)
    {
        public override double RollDeathPrevention(double lowest, double highest, SimulationContext ctx) => share;
    }

    private static FightOptions Options(bool deaths = true, DungeonProfile? dungeon = null) => new(Dungeon: dungeon)
    {
        IncomingDamage = true,
        Pattern = DamagePattern.None,
        Deaths = deaths,
        Party = [new PartyMemberSpec(TankName, Role.Tank, "Helena", 600, 0, new DamageTakenShares(1, 1, 1)), new PartyMemberSpec(ArcherName, Role.Dps, "Elarion", 450, 0)],
    };

    private static MonteCarloResult Fight(Action<SimulationContext> script, double? landing = 0.5, bool deaths = true, DungeonProfile? dungeon = null, int iterations = 1,
        bool rolled = false) =>
        new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(new CharacterBuild { Hero = "Vigour", Stamina = 500 });
            hero.FightBegun += ctx =>
            {
                if (landing is { } share) ctx.Outcomes = new FixedLanding(ctx.Outcomes, share);
                script(ctx);
            };
            return hero;
        }, AplParser.ParseScript("actions=variable,name=idle,value=1"))
            .Run(dungeon == null ? Duration : SimTime.FromSeconds(600), iterations, degreeOfParallelism: 1, fight: Options(deaths, dungeon), rollTypicalFight: rolled);

    private static void At(SimulationContext ctx, double seconds, Action<SimulationContext> act) => ctx.ScheduleAt(SimTime.FromSeconds(seconds), act);

    private static void Hit(SimulationContext ctx, PartyMember member, double amount, int id = 11, string name = "Strike") => IncomingFights.Hit(ctx, member, id, name, amount);

    private static double Rate(MonteCarloResult result, string member) => result.HealingDeficit!.Members.Single(m => m.Name == member).PerSecond;

    [Fact]
    public void A_Lethal_Hit_On_The_Hero_Or_A_Member_Is_A_Death_With_Its_Cause_And_The_Member_Lands_At_The_Rolled_Share()
    {
        var shares = new List<double>();
        var dead = new List<bool>();
        var heroMax = 0.0;
        var archerMax = 0.0;
        var result = Fight(ctx =>
        {
            At(ctx, 2, c =>
            {
                (heroMax, archerMax) = (c.HeroMember.Health.Max, c.Party[2].Health.Max);
                Hit(c, c.HeroMember, heroMax * 3);
                Hit(c, c.Party[2], archerMax * 3, 12, "Blast");
            });
            At(ctx, 3, c => shares.AddRange(c.Party.Select(m => Math.Round(m.Health.Share, 9))));
            At(ctx, 4, c => Hit(c, c.Party[2], archerMax * 3, 12, "Blast"));
            At(ctx, 9, c => dead.AddRange(c.Party.Select(m => m.Health.IsDead)));
        }, rolled: true);

        Assert.Equal([0.5, 1.0, 0.5], shares.Take(3));
        Assert.All(dead, Assert.False);
        Assert.Equal(1, result.Deaths!.Deaths);
        Assert.Equal(1, result.Deaths.FightsWithDeath);
        Assert.Equal(2, result.Deaths.FirstDeathTime!.Value, 9);
        Assert.Equal(0, result.Deaths.SecondsDead);
        Assert.Equal([new DeathCauseReport("Strike", 11, 1)], result.Deaths.ByAbility);
        Assert.Equal([TankName, ArcherName], result.PartyDeaths!.Members.Select(m => m.Name));
        Assert.Equal([0.0, 2.0], result.PartyDeaths.Members.Select(m => m.Deaths));
        Assert.Empty(result.PartyDeaths.Members[0].ByAbility!);
        Assert.Equal([new DeathCauseReport("Blast", 12, 2)], result.PartyDeaths.Members[1].ByAbility!);
        Assert.Equal([new DeathReport(2, result.DeathEvents![0].Member, "Strike", 11), new DeathReport(2, ArcherName, "Blast", 12), new DeathReport(4, ArcherName, "Blast", 12)],
            result.DeathEvents);

        var hero = heroMax * (0.5 + 2);
        var archer = archerMax * (0.5 + 2);
        var second = archerMax * (0.5 + 2.5);
        Assert.Equal(hero / FightSeconds, result.HealingDeficit!.HeroPerSecond, 6);
        Assert.Equal(0, Rate(result, TankName));
        Assert.Equal((archer + second) / FightSeconds, Rate(result, ArcherName), 6);
        Assert.Equal((hero + archer + second) / FightSeconds, result.HealingDeficit.PerSecond, 6);
        Assert.Equal(hero + archer, result.HealingDeficit.Timeline[2], 6);
        Assert.Equal(second, result.HealingDeficit.Timeline[4], 6);
        Assert.Equal(3, SimResult.From(result).PartyDeathsAFight);
    }

    [Fact]
    public void The_Landing_Roll_Is_From_30_To_70_Percent()
    {
        var shares = new List<double>();
        Fight(ctx =>
        {
            for (var i = 1; i < 10; i++)
            {
                At(ctx, i, c =>
                {
                    Hit(c, c.HeroMember, 1_000_000);
                    shares.Add(c.HeroMember.Health.Share);
                });
            }
        }, landing: null, iterations: 20);

        Assert.All(shares, share => Assert.InRange(share, 0.30, 0.70));
        Assert.InRange(shares.Min(), 0.30, 0.35);
        Assert.InRange(shares.Max(), 0.65, 0.70);
    }

    [Fact]
    public void The_Rescue_Is_Outside_The_Heros_Healing_And_The_Member_Keeps_Its_Auras_And_The_Hero_Its_Cast()
    {
        var kept = new List<bool>();
        var result = Fight(ctx =>
        {
            At(ctx, 1, c =>
            {
                foreach (var member in c.Party) member.Actor.Auras.Apply(Mark, c.CurrentTime);
            });
            At(ctx, 2, c =>
            {
                foreach (var member in c.Party) Hit(c, member, 1_000_000);
            });
            At(ctx, 3, c => kept.AddRange(c.Party.Select(m => m.Actor.Auras.HasAura(Mark, c.CurrentTime))));
        });

        Assert.Equal([true, true, true], kept);
        Assert.True(result.HealingDeficit!.PerSecond > 0);
        Assert.Null(result.MeanHps);
        Assert.Null(result.Healing);
        Assert.Null(result.HpsDistribution);
    }

    [Fact]
    public void A_Prevented_Death_Is_No_Death_And_No_Deficit()
    {
        var health = new List<double>();
        var result = Fight(ctx =>
        {
            At(ctx, 1, c => c.Party[2].BeforeDeath += (_, _) => true);
            At(ctx, 2, c => Hit(c, c.Party[2], 1_000_000));
            At(ctx, 3, c => health.Add(c.Party[2].Health.Current));
        });

        Assert.Equal([1.0], health);
        Assert.Equal(0, result.HealingDeficit!.PerSecond);
        Assert.All(result.PartyDeaths!.Members, m => Assert.Equal(0, m.Deaths));
    }

    [Fact]
    public void With_No_Deaths_The_Deficit_Counts_And_No_Death_Does()
    {
        static void Script(SimulationContext ctx) => At(ctx, 2, c =>
        {
            foreach (var member in c.Party) Hit(c, member, 1_000_000);
        });
        var with = Fight(Script, rolled: true);
        var without = Fight(Script, deaths: false, rolled: true);

        Assert.Equal(3, SimResult.From(with).PartyDeathsAFight);
        Assert.Equal(0, SimResult.From(without).PartyDeathsAFight);
        Assert.Empty(without.Deaths!.ByAbility);
        Assert.Null(without.DeathEvents);
        Assert.True(without.HealingDeficit!.PerSecond > 0);
        Assert.Equal(JsonSerializer.Serialize(with.HealingDeficit), JsonSerializer.Serialize(without.HealingDeficit));
    }

    [Fact]
    public void Staggered_Damage_That_Kills_Has_Deferred_Fate_As_Its_Cause()
    {
        var profile = RankingFixture.Profile("Aeona");
        var result = SimResult.From(new MonteCarloSimulator(profile.Build, AplParser.ParseScript(profile.ActionList))
            .Run(SimTime.FromSeconds(120), iterations: 100, degreeOfParallelism: 4, fight: new SimSettings(100, 120, Seed: 1).FightFor(profile), seeds: FightSeeds.Of(1)));
        var causes = result.PartyDeaths!.Members.SelectMany(m => m.ByAbility!).Concat(result.Deaths!.ByAbility).ToList();

        Assert.Contains(causes, c => c is { Name: "Aura of Deferred Fate", Id: 1_002_696 });
        Assert.DoesNotContain(causes, c => c.Name == DeathCauseReport.NoHitName);
    }

    [Fact]
    public void Lethal_Hits_On_The_Whole_Party_In_A_Dungeon_Leave_No_Pause()
    {
        var dungeon = DungeonProfile.Parse("dungeon=Test\ndifficulty=1\ntime_limit=600\npull.1=/duration=100\npull.1+=/count=1,name=Imp,hit_points=1000000");
        var spirit = new List<double>();
        var result = Fight(ctx =>
        {
            for (var i = 10; i <= 40; i += 10)
            {
                At(ctx, i, c =>
                {
                    foreach (var member in c.Party) Hit(c, member, 1_000_000);
                });
            }
            At(ctx, 9.9, c => spirit.Add(c.Player.ResourceAmount(Hero.SpiritPoints)));
            At(ctx, 10.1, c => spirit.Add(c.Player.ResourceAmount(Hero.SpiritPoints)));
        }, dungeon: dungeon);

        Assert.Equal(4, result.Deaths!.Deaths);
        Assert.All(result.PartyDeaths!.Members, m => Assert.Equal(4, m.Deaths));
        Assert.True(spirit[1] >= spirit[0]);
    }

    [Fact]
    public void A_Healer_Has_No_External_Healing_And_No_Enemy_On_The_Hero_And_Its_Margin_Is_Of_Its_Dps()
    {
        var profile = RankingFixture.Profile("Vigour");
        var settings = new SimSettings(8, 60, Seed: 1);
        var targetsHero = new List<bool>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(profile.Build);
            var condition = BoundExpression.Bind(AplParser.ParseExpression("target.targets_hero"), hero);
            hero.FightBegun += ctx => At(ctx, 30, c => targetsHero.Add(condition.Evaluate(c)));
            return hero;
        }, AplParser.ParseScript(profile.ActionList));
        var result = SimResult.From(simulator.Run(SimTime.FromSeconds(60), 8, degreeOfParallelism: 1, fight: settings.FightFor(profile), seeds: FightSeeds.Of(1)));

        Assert.Equal(Enumerable.Repeat(false, 8), targetsHero);
        Assert.NotNull(result.HealingDeficit);
        Assert.Null(result.MeanExternalHealingRequired);
        Assert.Null(result.ExternalHealingTimeline);
        Assert.Equal(DpsMoments.MarginPercentOf(result.StandardDeviation, 8, result.MeanDps), result.MarginPercent);
    }

    [Theory]
    [InlineData("Vigour")]
    [InlineData("Sylvie")]
    [InlineData("Aeona")]
    public async Task A_Healers_Chunks_Combine_To_The_Runs_Deaths_And_Deficit_Through_Json(string hero)
    {
        var profile = RankingFixture.Profile(hero);
        var settings = new SimSettings(6, 60, DegreeOfParallelism: 4, Seed: 1);
        var whole = await new LocalSimEngine().SimulateAsync(profile, settings);
        var duration = SimTime.FromSeconds(60);
        var simulator = new MonteCarloSimulator(profile.Build, AplParser.ParseScript(profile.ActionList));
        var chunks = Enumerable.Range(0, MonteCarloSimulator.ChunkCount(6))
            .Select(i => simulator.RunChunk(i, duration, 6, FightSeeds.Of(1), fight: settings.FightFor(profile)))
            .Select(c => JsonSerializer.Deserialize<MonteCarloChunk>(JsonSerializer.Serialize(c, SimChunks.Json), SimChunks.Json)!)
            .ToList();
        var combined = SimResult.From(MonteCarloSimulator.Combine(chunks, duration, 6, FightSeeds.Of(1)));

        Assert.True(whole.HealingDeficit!.PerSecond > 0);
        Assert.True(whole.PartyDeathsAFight > 0);
        Assert.Equal(whole.HealingDeficit.PerSecond, whole.HealingDeficit.HeroPerSecond + whole.HealingDeficit.Members.Sum(m => m.PerSecond), 6);
        foreach (var part in new Func<SimResult, object?>[] { r => r.HealingDeficit, r => r.Deaths, r => r.PartyDeaths, r => r.MeanHps })
            Assert.Equal(JsonSerializer.Serialize(part(whole)), JsonSerializer.Serialize(part(combined)));
        var json = JsonSerializer.Serialize(whole, JsonSerializerOptions.Web);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<SimResult>(json, JsonSerializerOptions.Web), JsonSerializerOptions.Web));
    }

    [Fact]
    public void A_Healers_Result_Saved_Before_The_Deficit_Opens_With_Its_Deaths()
    {
        const string json = """
            {"meanDps":100,"minDps":90,"maxDps":110,"standardDeviation":5,"abilityDps":{},"iterations":10,"durationSeconds":300,"meanHps":2185,
             "deaths":{"deaths":0.99,"fightsWithDeath":0.99,"firstDeathTime":60,"secondsDead":240,"byAbility":[]},
             "partyDeaths":{"members":[{"name":"Helena","deaths":1}],"fightsWithEveryMemberDead":0.9}}
            """;
        var result = JsonSerializer.Deserialize<SimResult>(json, JsonSerializerOptions.Web)!;

        Assert.Null(result.HealingDeficit);
        Assert.Null(result.PartyDeathsAFight);
        Assert.Equal(240, result.Deaths!.SecondsDead);
        var member = Assert.Single(result.PartyDeaths!.Members);
        Assert.Equal(1, member.Deaths);
        Assert.Null(member.ByAbility);
    }

    [Fact]
    public async Task The_Full_Results_Of_A_Healers_Ranking_Have_The_Deaths_And_The_Deficit()
    {
        var request = RankingFixture.Request("Sylvie", 2, seconds: 60);
        var ranked = await new LocalSimEngine().RankAsync(request);

        Assert.Equal(RankMeasure.Hps, request.Options.Focus.Survival);
        Assert.NotEmpty(ranked.Results);
        Assert.All(ranked.Results, r =>
        {
            Assert.True(r.Result.PartyDeathsAFight > 0);
            Assert.True(r.Result.HealingDeficit!.PerSecond > 0);
        });
    }

    [Fact]
    public void The_Text_Summary_Has_The_Partys_Deaths_Their_Causes_And_The_Deficit()
    {
        var result = Fight(ctx => At(ctx, 2, c =>
        {
            Hit(c, c.HeroMember, 1_000_000);
            Hit(c, c.Party[2], 1_000_000, 12, "Blast");
        }));
        var lines = Cli.TextSummary.Format(SimResult.From(result)).Split(Environment.NewLine)
            .Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), " +", " ")).ToList();
        var culture = System.Globalization.CultureInfo.InvariantCulture;

        Assert.Contains("Deaths a fight 1.00", lines);
        Assert.Contains("by Strike 1.00", lines);
        Assert.Contains($"Deaths of {TankName} a fight 0.00", lines);
        Assert.Contains($"Deaths of {ArcherName} a fight 1.00", lines);
        Assert.Contains("by Blast 1.00", lines);
        Assert.Contains($"Healing deficit {result.HealingDeficit!.PerSecond.ToString("N1", culture)}", lines);
        Assert.Contains($"{ArcherName} {Rate(result, ArcherName).ToString("N1", culture)}", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("EHRPS", StringComparison.Ordinal) || l.StartsWith("Death-prevention", StringComparison.Ordinal));
    }
}
