using System.Text.Json;
using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class PartyHealthTests
{
    [Fact]
    public void Helenas_Record_Has_Her_Game_Data_Values()
    {
        var helena = GameHeroData.ByName("helena")!;

        Assert.Equal(22, helena.Id);
        Assert.Equal("Helena", helena.Name);
        Assert.Equal(Role.Tank, helena.Role);
        Assert.Equal(MainStat.Strength, helena.MainStat);
        Assert.Equal(2556, helena.BaseHealth);
        Assert.Equal(76.9365, helena.StaminaToMaxHealthMultiplier);
        Assert.Equal(0.05, helena.DodgeChance);
        Assert.Equal(0.05, helena.ParryChance);
        Assert.Equal(0.15, helena.BlockChance);
        Assert.Equal(9, helena.DamageThreatMultiplier);
        Assert.Equal(0.75, helena.HealThreatMultiplier);
        Assert.Equal(1, helena.IncomingDamageMultiplier);
        Assert.True(helena.Melee);
        Assert.Equal(helena, new Helena().Record);
    }

    [Fact]
    public void Vigours_Record_Has_His_Game_Data_Values()
    {
        var vigour = GameHeroData.ByName("Vigour")!;

        Assert.Equal(20, vigour.Id);
        Assert.Equal("Vigour", vigour.Name);
        Assert.Equal(Role.Healer, vigour.Role);
        Assert.Equal(MainStat.Intellect, vigour.MainStat);
        Assert.Equal(1692, vigour.BaseHealth);
        Assert.Equal(52.158, vigour.StaminaToMaxHealthMultiplier);
        Assert.Equal(0.05, vigour.DodgeChance);
        Assert.Equal(0, vigour.ParryChance);
        Assert.Equal(0, vigour.BlockChance);
        Assert.Equal(1, vigour.DamageThreatMultiplier);
        Assert.Equal(0.5, vigour.HealThreatMultiplier);
        Assert.Equal(1, vigour.IncomingDamageMultiplier);
        Assert.False(vigour.Melee);
        Assert.Equal(vigour, HeroImporter.Import(new CharacterBuild { Hero = "Vigour" }).Record);
    }

    [Fact]
    public void Every_Hero_Record_Is_In_The_Table()
    {
        Assert.Equal(12, GameHeroData.Heroes.Count);
        Assert.All(Catalog.Heroes.Keys, h => Assert.NotNull(GameHeroData.ByName(h)));
        Assert.Equal(3, GameHeroData.Heroes.Count(h => h.Role == Role.Healer));
        Assert.Null(GameHeroData.ByName("Nobody"));
    }

    [Fact]
    public void A_Tanks_Max_Health_Comes_From_Stamina()
    {
        var helena = HeroImporter.Import(new CharacterBuild { Hero = "Helena", Stamina = 500 });

        Assert.Equal(48717.9, helena.Stats.MaxHealth, 6);
        Assert.Equal(48717.9, new SimulationContext(helena).HeroMember.Health.Max, 6);
    }

    [Fact]
    public void A_Dps_Heroes_Max_Health_Comes_From_Stamina_And_A_Legendary_Item()
    {
        var plain = HeroImporter.Import(new CharacterBuild { Hero = "Rime", Stamina = 326 });
        var legendary = HeroImporter.Import(new CharacterBuild
        {
            Hero = "Rime",
            Stamina = 326,
            LegendaryItemIds = [GameHeroData.Legendaries["Rime"].Keys.First()],
        });

        Assert.Equal(24332.026, plain.Stats.MaxHealth, 6);
        Assert.Equal(24332.026, legendary.Stats.MaxHealth, 6);
        legendary.ResetForIteration();
        Assert.Equal(26765.2286, legendary.MaxHealth(SimTime.Zero), 4);
        Assert.Equal(26765.2286, new SimulationContext(legendary).HeroMember.Health.Max, 4);
    }

    [Fact]
    public void A_Tanks_Logged_Max_Health_Replaces_The_Formula()
    {
        var helena = HeroImporter.Import(new CharacterBuild { Hero = "Helena", Stamina = 500, MaxHealth = 50000 });

        Assert.Equal(50000, helena.Stats.MaxHealth);

        var legendary = HeroImporter.Import(new CharacterBuild
        {
            Hero = "Helena",
            Stamina = 500,
            MaxHealth = 50000,
            LegendaryItemIds = [GameHeroData.Legendaries["Helena"].Keys.First()],
        });
        legendary.ResetForIteration();
        Assert.Equal(50000, legendary.MaxHealth(SimTime.Zero), 6);
    }

    [Fact]
    public void A_Dps_Heroes_Build_Max_Health_Leaves_The_Formula()
    {
        var rime = HeroImporter.Import(new CharacterBuild { Hero = "Rime", Stamina = 326, MaxHealth = 26765 });

        Assert.Null(rime.Stats.LoggedMaxHealth);
        Assert.Equal(24332.026, rime.Stats.MaxHealth, 6);
    }

    [Fact]
    public void A_Member_At_Zero_Dies_And_Its_Auras_End()
    {
        var (ctx, hero) = Fight("Rime");
        var member = ctx.HeroMember;
        var buff = AuraDef.Effect("Buff", 9001, 30);
        var kept = AuraDef.Effect("Kept", 9002, 30) with { KeepsOnDeath = true };
        hero.Auras.Apply(buff, ctx.CurrentTime);
        hero.Auras.Apply(kept, ctx.CurrentTime);
        var died = 0;
        var heroDied = 0;
        member.Died += (_, _) => died++;
        hero.OnDied += _ => heroDied++;

        var max = member.Health.Max;
        Assert.Equal(1000, member.Health.Lose(1000, ctx));
        Assert.Equal(max - 1000, member.Health.Current);
        Assert.False(member.Health.IsDead);

        Assert.Equal(max - 1000, member.Health.Lose(max * 2, ctx));
        Assert.True(member.Health.IsDead);
        Assert.Equal(0, member.Health.Current);
        Assert.Equal(0, member.Health.Share);
        Assert.Equal(1, died);
        Assert.Equal(1, heroDied);
        Assert.False(hero.Auras.HasAura(buff, ctx.CurrentTime));
        Assert.True(hero.Auras.HasAura(kept, ctx.CurrentTime));
        Assert.Equal(0, member.Health.Lose(100, ctx));
        Assert.Equal(0, member.Health.Restore(100, ctx));
        Assert.Equal(1, died);
    }

    [Fact]
    public void A_Dead_Hero_Casts_Nothing()
    {
        var (ctx, hero) = Fight("Rime");
        var frostBolt = hero.GetAbility<FrostBolt>()!;
        ctx.Kill(ctx.HeroMember);

        var attempt = ctx.BeginCast(hero, frostBolt, hero.CurrentTarget);

        Assert.False(attempt.Succeeded);
        Assert.Equal("dead", attempt.Reason);
        Assert.Null(hero.CurrentCast);
    }

    [Fact]
    public void Death_Ends_The_Cast()
    {
        var (ctx, hero) = Fight("Rime");
        Assert.True(ctx.BeginCast(hero, hero.GetAbility<FrostBolt>()!, hero.CurrentTarget).Succeeded);
        Assert.NotNull(hero.CurrentCast);

        ctx.HeroMember.Health.Lose(ctx.HeroMember.Health.Max, ctx);

        Assert.Null(hero.CurrentCast);
    }

    [Fact]
    public void Before_Death_Keeps_The_Member_At_One_Health_Once_For_Each_Call()
    {
        var (ctx, _) = Fight("Rime");
        var member = ctx.HeroMember;
        var calls = 0;
        member.BeforeDeath += (_, _) => ++calls == 1;

        member.Health.Lose(member.Health.Max * 2, ctx);
        Assert.Equal(1, member.Health.Current);
        Assert.False(member.Health.IsDead);

        member.Health.Lose(5, ctx);
        Assert.Equal(2, calls);
        Assert.True(member.Health.IsDead);
    }

    [Fact]
    public void Revive_Brings_A_Dead_Member_Back_At_A_Share_Of_Its_Health()
    {
        var (ctx, hero) = Fight("Rime");
        var member = ctx.HeroMember;
        var revived = 0;
        member.Revived += (_, _) => revived++;
        Assert.False(ctx.Revive(member, 0.4));

        ctx.Kill(member);
        Assert.True(ctx.Revive(member, 0.4));

        Assert.False(member.Health.IsDead);
        Assert.Equal(0.4 * member.Health.Max, member.Health.Current, 6);
        Assert.Equal(0.4, member.Health.Share, 9);
        Assert.Equal(1, revived);
        Assert.True(ctx.BeginCast(hero, hero.GetAbility<FrostBolt>()!, hero.CurrentTarget).Succeeded);
        Assert.Equal(100, member.Health.Restore(100, ctx));
    }

    [Fact]
    public void Without_Deaths_Health_Stops_At_One()
    {
        var (ctx, _) = Fight("Rime");
        ctx.Deaths = false;
        var member = ctx.HeroMember;

        member.Health.Lose(member.Health.Max * 3, ctx);
        member.Health.Lose(1000, ctx);

        Assert.Equal(1, member.Health.Current);
        Assert.False(member.Health.IsDead);
    }

    [Fact]
    public void The_Deaths_Setting_Reaches_The_Fight()
    {
        var profile = SimProfile.Parse("rime=\"r\"\ndeaths=false\n");

        Assert.False(profile.Settings.Deaths);
        Assert.False(profile.Settings.Fight.Deaths);
        Assert.Contains("deaths=false", profile.Format());
        Assert.False(SimProfile.Parse(profile.Format()).Settings.Deaths);
        Assert.True(SimProfile.Parse("rime=\"r\"\n").Settings.Fight.Deaths);
        Assert.DoesNotContain("deaths=", SimProfile.Parse("rime=\"r\"\n").Format());
    }

    [Theory]
    [InlineData("helena")]
    [InlineData("xavian")]
    [InlineData("vigour")]
    public void The_Incoming_Damage_Setting_Round_Trips_Through_Its_Text(string hero)
    {
        var profile = SimProfile.Parse($"{hero}=\"h\"\nincoming_damage=true\n");

        Assert.True(profile.Settings.IncomingDamage);
        Assert.True(profile.Settings.Fight.IncomingDamage);
        Assert.Contains(SimProfile.IncomingDamage, profile.SettingKeys);
        Assert.DoesNotContain("incoming_damage=", profile.Format());
        Assert.True(SimProfile.Parse(profile.Format()).Settings.IncomingDamage);
        Assert.Equal(profile.Format(), SimProfile.Parse(profile.Format()).Format());
        Assert.Empty(SimProfile.Problems(profile.Format()));

        var off = SimProfile.Parse($"{hero}=\"h\"\nincoming_damage=false\n");
        Assert.False(off.Settings.IncomingDamage);
        Assert.False(off.Settings.Fight.IncomingDamage);
        Assert.Contains("incoming_damage=false", off.Format());
        Assert.False(SimProfile.Parse(off.Format()).Settings.IncomingDamage);
        Assert.True(SimProfile.Parse($"{hero}=\"h\"\n").Settings.IncomingDamage);
    }

    [Fact]
    public void The_Incoming_Damage_Setting_Is_One_Of_The_True_Or_False_Settings()
    {
        Assert.Contains(SimProfile.IncomingDamage, SimProfile.SettingNames);
        Assert.Contains(SimProfile.IncomingDamage, SimProfile.BoolSettingNames);
        var problem = Assert.Single(SimProfile.Problems("helena=\"h\"\nincoming_damage=yes"));
        Assert.Equal(2, problem.Line);
        Assert.Equal("'yes' is not true or false", problem.Problem);
    }

    [Theory]
    [InlineData("rime")]
    [InlineData("mara")]
    [InlineData("elarion")]
    public void A_Dps_Heros_Fight_Has_No_Incoming_Damage_Or_Standard_Party_With_Incoming_Damage_On(string hero)
    {
        var text = $"{hero}=\"d\"\niterations=5\nincoming_damage=true\n";

        Assert.Empty(SimProfile.Problems(text));
        var sim = SimProfile.Parse(text);
        Assert.True(sim.Settings.IncomingDamage);
        var fight = sim.Settings.FightFor(sim.Profile);
        Assert.False(fight.IncomingDamage);
        Assert.Empty(fight.Party);
    }

    [Theory]
    [InlineData("helena", true)]
    [InlineData("vigour", true)]
    [InlineData("rime", false)]
    public void Incoming_Damage_Is_On_Without_A_Line_For_A_Tank_Or_A_Healer(string hero, bool takesHits)
    {
        var on = SimProfile.Parse($"{hero}=\"d\"\n");
        var off = SimProfile.Parse($"{hero}=\"d\"\nincoming_damage=false\n");

        Assert.True(on.Settings.IncomingDamage);
        Assert.Equal(takesHits, on.Settings.FightFor(on.Profile).IncomingDamage);
        Assert.False(off.Settings.FightFor(off.Profile).IncomingDamage);
    }

    [Fact]
    public void Incoming_Damage_In_A_Text_Of_Settings_Alone_Is_No_Problem()
    {
        Assert.Empty(SimProfile.Problems("iterations=5\nincoming_damage=true\n"));
    }

    [Fact]
    public void The_Party_Of_Fight_Options_Round_Trips_Through_Json()
    {
        var options = new FightOptions(LengthVariance: 0.2)
        {
            Party = [new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700), new PartyMemberSpec("Healy", Role.Healer, "Vigour", 450, 300)],
            Deaths = false,
        };

        var read = JsonSerializer.Deserialize<FightOptions>(JsonSerializer.Serialize(options, JsonSerializerOptions.Web), JsonSerializerOptions.Web)!;

        Assert.Equal(options.Party, read.Party);
        Assert.False(read.Deaths);
        Assert.Equal(0.2, read.LengthVariance);
        Assert.Empty(FightOptions.Default.Party);
        Assert.True(FightOptions.Default.Deaths);
    }

    [Fact]
    public void A_Party_Of_Two_Tanks_And_Three_Dps_Heroes()
    {
        var (ctx, hero) = Fight("Rime");
        PartyMemberSpec[] specs =
        [
            new("Tank one", Role.Tank, "Helena", 600, 700),
            new("Tank two", Role.Tank, "Xavian", 500, 650),
            new("Archer", Role.Dps, "Elarion", 450, 300),
            new("Rogue", Role.Dps, "Mara", 400, 320),
        ];

        ctx.MakeParty(specs);

        Assert.Equal(5, ctx.Party.Count);
        Assert.Same(ctx.HeroMember, ctx.Party[0]);
        Assert.Same(hero, ctx.Party[0].Actor);
        Assert.Equal([Role.Dps, Role.Tank, Role.Tank, Role.Dps, Role.Dps], ctx.Party.Select(m => m.Record.Role));
        Assert.All(ctx.Party.Skip(1), m => Assert.IsType<PartyActor>(m.Actor));
        Assert.Equal([48717.9, 39142.5, 25022.65, 23123.6], ctx.Party.Skip(1).Select(m => Math.Round(m.Health.Max, 6)));
        Assert.All(ctx.Party, m => Assert.Equal(m.Health.Max, m.Health.Current));
        Assert.Equal(700, ctx.Party[1].Actor.Stats.Armor);
        Assert.Equal("Tank one", ctx.Party[1].Actor.Name);

        ctx.MakeParty([]);
        Assert.Single(ctx.Party);
    }

    [Fact]
    public void A_Fight_With_No_Specs_Has_The_Hero_Alone()
    {
        var (ctx, hero) = Fight("Rime");

        Assert.Single(ctx.Party);
        Assert.True(ctx.HeroMember.IsHero);
        Assert.Equal("Rime", ctx.HeroMember.Spec.Hero);
    }

    [Fact]
    public void Only_The_Hero_Takes_Damage_In_A_Tanks_Sim()
    {
        var (ctx, _) = Fight("Helena");
        ctx.MakeParty([new("Healy", Role.Healer, "Vigour", 450, 300), new("Archer", Role.Dps, "Elarion", 450, 300)]);

        Assert.Equal([true, false, false], ctx.Party.Select(m => m.TakesDamage));
    }

    [Fact]
    public void Every_Member_Takes_Damage_In_A_Healers_Sim()
    {
        var healer = HeroImporter.Import(new CharacterBuild { Hero = "Vigour" });
        var ctx = new SimulationContext(healer);
        ctx.MakeParty([new("Tanky", Role.Tank, "Helena", 600, 700), new("Archer", Role.Dps, "Elarion", 450, 300)]);

        Assert.Equal([true, true, true], ctx.Party.Select(m => m.TakesDamage));
    }

    [Fact]
    public void A_Spec_With_No_Hero_Record_Is_Refused()
    {
        var (ctx, _) = Fight("Rime");

        Assert.Throws<ArgumentException>(() => ctx.MakeParty([new("Who", Role.Dps, "Nobody", 400, 300)]));
    }

    [Fact]
    public void A_Party_Actor_Casts_Nothing()
    {
        var actor = new PartyActor(new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700), GameHeroData.ByName("Helena")!);

        Assert.IsNotType<Hero>(actor, exactMatch: false);
        Assert.Equal(600, actor.Stats.Stamina);
    }

    [Fact]
    public void A_Sims_Fights_Make_The_Party_Of_Their_Options()
    {
        var build = new CharacterBuild { Hero = "Rime", Stamina = 326, PrimaryStat = 500 };
        var options = new FightOptions { Party = [new("Tanky", Role.Tank, "Helena", 600, 700)], Deaths = false };
        var lists = Core.APL.AplParser.ParseScript("actions=frost_bolt");

        var withParty = new MonteCarloSimulator(build, lists).Run(SimTime.FromSeconds(30), iterations: 2, degreeOfParallelism: 1, fight: options);
        var alone = new MonteCarloSimulator(build, lists).Run(SimTime.FromSeconds(30), iterations: 2, degreeOfParallelism: 1);

        Assert.Equal(alone.MeanDps, withParty.MeanDps);
    }

    private readonly record struct FightRun(SimulationContext Context, Hero Hero);

    private static FightRun Fight(string hero)
    {
        var imported = HeroImporter.Import(new CharacterBuild { Hero = hero, Stamina = 400, PrimaryStat = 500 });
        var ctx = new SimulationContext(imported);
        imported.CurrentTarget = ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 100_000_000);
        return new FightRun(ctx, imported);
    }
}
