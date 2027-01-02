using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class PartyCompositionTests
{
    private const string Rime = "rime=\"x\"\n";

    [Fact]
    public void The_Holy_Trinity_Is_One_On_Every_HolyTrinityNerf_Table_And_Has_No_Aura()
    {
        var trinity = PartyComposition.Default;
        Assert.Equal(new PartyComposition(1, 1, 2), trinity);
        Assert.Equal(1.0, trinity.EnemyHealth);
        Assert.Equal(1.0, trinity.EnemyPrimaryStat);
        Assert.Equal(1.0, trinity.HeroDamage);
        Assert.Equal(1.0, trinity.HealingTaken);
        Assert.Equal(0.0, trinity.EnemyDamageTakenAmp);
        Assert.Empty(trinity.HeroAuras(difficulty: 10));
    }

    [Theory]
    [InlineData("Rime", "Mara", 1.0, 0.0)]
    [InlineData("Aeona", "Mara", 1.15, 0.0)]
    [InlineData("Aeona", "Sylvie", 1.35, 0.4)]
    [InlineData("Aeona", null, 1.0, 0.0)]
    public void A_Replay_Has_The_HolyTrinityNerf_Hero_Damage_Of_Its_Logged_Party(string third, string? fourth, double damage, double amp)
    {
        var hero = Replayed(["Aeona", "Helena", third, fourth]);
        var alone = Replayed(["Aeona"]);
        Assert.Equal(damage, hero.DamageScale(SimTime.Zero) / alone.DamageScale(SimTime.Zero), 9);
        Assert.Equal(amp, hero.EnemyDamageTakenAmp);
    }

    private static Hero Replayed(string?[] party)
    {
        var players = new Dictionary<string, ReplayPartyMember>();
        for (var i = 0; i < party.Length; i++) players[$"{i + 1}"] = new ReplayPartyMember { Hero = party[i] };
        var script = new ReplayScript
        {
            Schema = ReplayScript.SchemaVersion,
            DurationSeconds = 1,
            Player = new ReplayPlayer { Id = 1, Name = "Tester", Hero = "Aeona" },
            Character = new CharacterBuild { Hero = "Aeona", PrimaryStat = 200, Stamina = 500 },
            Players = players,
        };
        var hero = ReplayDriver.CreateHero(script);
        new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        return hero;
    }

    [Fact]
    public void Each_HolyTrinityNerf_Table_Takes_Its_Level_From_Its_Role_Count()
    {
        var noTank = new PartyComposition(0, 2, 2);
        Assert.Equal(1.2, noTank.EnemyHealth);
        Assert.Equal(1.0, noTank.EnemyPrimaryStat);
        Assert.Equal(1.15, noTank.HeroDamage);
        Assert.Equal(0.85, noTank.HealingTaken);

        var healers = new PartyComposition(1, 3, 0);
        Assert.Equal(1.25, healers.EnemyPrimaryStat);
        Assert.Equal(1.35, healers.HeroDamage);
        Assert.Equal(0.7, healers.HealingTaken);
        Assert.Equal(0.4, healers.EnemyDamageTakenAmp);
        Assert.Equal(1.0, new PartyComposition(0, 4, 0).EnemyDamageTakenAmp);
        Assert.Equal(0.65, new PartyComposition(4, 0, 0).EnemyHealth);
    }

    [Fact]
    public void The_HolyTrinityNerf_No_Tank_Multipliers_Move_In_A_Line_From_Difficulty_1_To_19()
    {
        Assert.Equal(0.8, PartyComposition.NoTankPhysical(1), 9);
        Assert.Equal(0.65, PartyComposition.NoTankPhysical(10), 9);
        Assert.Equal(0.5, PartyComposition.NoTankPhysical(19), 9);
        Assert.Equal(0.5, PartyComposition.NoTankPhysical(38), 9);
        Assert.Equal(0.9, PartyComposition.NoTankMagic(1), 9);
        Assert.Equal(0.75, PartyComposition.NoTankMagic(38), 9);
        Assert.Equal(1.0, PartyComposition.NoTankArea(1), 9);
        Assert.Equal(1.7, PartyComposition.NoTankArea(38), 9);
        Assert.Equal(3, new PartyComposition(0, 2, 2).HeroAuras(difficulty: 19).Count());
    }

    [Fact]
    public void The_HolyTrinityNerf_Healer_Amp_Grows_As_The_Enemy_Loses_Health()
    {
        Assert.Equal(1.0, PartyComposition.EnemyDamageTakenFactor(1.0, healthFraction: 1.0), 9);
        Assert.Equal(1.6, PartyComposition.EnemyDamageTakenFactor(1.0, healthFraction: 0.4), 9);
        Assert.Equal(1.24, PartyComposition.EnemyDamageTakenFactor(0.4, healthFraction: 0.4), 9);
    }

    [Fact]
    public void A_Profile_Line_Gives_The_Roles_Besides_The_Hero()
    {
        var profile = SimProfile.Parse(Rime + "party_composition=0/2/1\n");
        Assert.Equal(new PartyComposition(0, 2, 1), profile.Settings.Composition);
        Assert.Equal(new PartyComposition(0, 2, 2), profile.Settings.CompositionFor(Role.Dps));
        Assert.Contains("party_composition=0/2/1", profile.Format());
        Assert.Null(SimProfile.Parse(Rime + "party_composition=default\n").Settings.Composition);
        Assert.Equal(PartyComposition.Default, SimProfile.Parse(Rime).Settings.CompositionFor(Role.Dps));
        Assert.Equal(PartyComposition.Default, SimProfile.Parse(Rime).Settings.CompositionFor(Role.Tank));
    }

    [Theory]
    [InlineData("party_composition=1/1/2\n")]
    [InlineData("party_composition=1/1\n")]
    [InlineData("party_composition=a/1/1\n")]
    [InlineData("party_composition=0/2/1\nparty_member=Tom,role=healer\nparty_member=Gwen,role=tank\nparty_member=Ada,role=dps\n")]
    public void A_Party_Of_Other_Than_4_Or_A_Line_Unlike_Its_Members_Is_A_Problem(string lines) =>
        Assert.NotEmpty(SimProfile.Problems(Rime + lines));

    [Fact]
    public void Party_Member_Lines_Give_The_Composition()
    {
        var profile = SimProfile.Parse(Rime + "party_composition=1/1/1\nparty_member=Tom,role=healer\nparty_member=Gwen,role=tank\nparty_member=Ada,hero=Mara\n");
        Assert.Equal(PartyComposition.Default, profile.Settings.CompositionFor(Role.Dps));
        Assert.Equal(new PartyComposition(0, 1, 3),
            SimProfile.Parse(Rime + "party_member=Tom,role=healer\nparty_member=Ada\nparty_member=Bo\n").Settings.CompositionFor(Role.Dps));
    }

    [Fact]
    public void A_Custom_Party_Fills_Each_Role_With_Its_Standard_Heroes_First()
    {
        var members = StandardParty.For(new PartyComposition(0, 3, 0), "Vigour");
        Assert.Equal(["Sylvie", "Aeona", "Sylvie"], members.Select(m => m.Hero));
        Assert.Equal(["Sylvie", "Aeona", "Sylvie 2"], members.Select(m => m.Name));
        Assert.Equal(StandardParty.For(Role.Dps, "Elarion"), StandardParty.For(StandardParty.OthersOf(Role.Dps), "Elarion"));
        Assert.Equal(["Helena", "Vigour", "Mara"], StandardParty.For(Role.Dps, "Elarion").Select(m => m.Hero));
    }

    [Fact]
    public void Two_Healers_Scale_A_Dps_Sims_Damage_By_The_HolyTrinityNerf_Healer_Level()
    {
        var profile = SimProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", "winter-reset_rime.simc"));
        var actions = DefaultActionLists.Read("Rime", DefaultActionLists.DefaultName)!;
        var build = profile.Profile.Build;
        double Dps(PartyComposition? others)
        {
            var settings = new SimSettings(Iterations: 1000, DurationSeconds: 120, Composition: others, HealthFollowsTime: false, Seed: 1);
            var sim = new MonteCarloSimulator(() => HeroImporter.Import(build), AplParser.ParseScript(actions));
            return sim.Run(SimTime.FromSeconds(120), 1000, 1, FightSeeds.Of(1), 1, fight: settings.FightFor(profile.Profile with { ActionList = actions })).MeanDps;
        }
        var ratio = Dps(new PartyComposition(1, 2, 0)) / Dps(null);
        Assert.InRange(ratio, 1.13, 1.17);
    }
}
