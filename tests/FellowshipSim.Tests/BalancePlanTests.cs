using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Balance;

namespace FellowshipSim.Tests;

public class BalancePlanTests
{
    private static readonly BalanceSettings Settings = new(Iterations: 3, FirstSeed: 7, DegreeOfParallelism: 1);

    [Fact]
    public void A_Plan_Has_An_Entry_For_Each_Catalog_Hero_With_Its_Balance_Profile()
    {
        var plan = BalancePlan.For(Settings);

        Assert.Equal(Catalog.Heroes.Keys.Order(StringComparer.Ordinal), plan.Entries.Select(e => e.Hero));
        Assert.All(plan.Entries, e => Assert.Equal(BalanceProfiles.ProfileName, e.ProfileName));
        Assert.All(plan.Entries, e => Assert.Equal(BalanceProfiles.Read(e.Hero), e.ProfileText));
        Assert.Equal(Settings, plan.Settings);
    }

    [Fact]
    public void Each_Built_In_Sim_Profiles_Text_Parses_To_The_Same_Text()
    {
        var plan = BalancePlan.For(Settings);

        Assert.All(plan.Entries, entry =>
        {
            string text = plan.SimProfileOf(entry).Format();
            Assert.Equal(text, SimProfile.Parse(text).Format());
        });
    }

    [Fact]
    public void Incoming_Damage_Is_On_For_Tanks_And_Healers_Alone()
    {
        var plan = new BalancePlan(Settings, BalanceFixture.Entries);
        Assert.Contains(plan.Entries, e => GameHeroData.ByName(e.Hero)!.Role == Role.Dps);
        Assert.Contains(plan.Entries, e => GameHeroData.ByName(e.Hero)!.Role == Role.Tank);
        Assert.Contains(plan.Entries, e => GameHeroData.ByName(e.Hero)!.Role == Role.Healer);

        foreach (var entry in plan.Entries)
        {
            var sim = plan.SimProfileOf(entry);
            Assert.Equal(GameHeroData.ByName(entry.Hero)!.Role is Role.Tank or Role.Healer, sim.Settings.IncomingDamage);
            Assert.Null(sim.Settings.Party);
            Assert.Null(sim.Settings.Pattern);
        }
    }

    [Fact]
    public void A_Sim_Profile_Has_The_Default_Dungeon_And_The_Settings()
    {
        var plan = new BalancePlan(Settings, BalanceFixture.Entries);

        foreach (var entry in plan.Entries)
        {
            var sim = plan.SimProfileOf(entry);
            Assert.Equal(entry.Hero, sim.Profile.Build.Hero, StringComparer.OrdinalIgnoreCase);
            Assert.Equal(DefaultDungeons.Default.Format(), sim.Settings.Dungeon!.Format());
            Assert.Equal(3, sim.Settings.Iterations);
            Assert.Equal(7, sim.Settings.FirstSeed);
            Assert.Equal(1, sim.Settings.DegreeOfParallelism);
            Assert.Equal(0, sim.Settings.TargetError);
            Assert.NotEmpty(sim.Profile.ActionList);
        }
    }

    [Fact]
    public void The_Settings_Replace_A_Profiles_Own_Setting_And_Dungeon_Lines()
    {
        var row = BalanceFixture.Report.Rows[0];
        var entry = new BalanceEntry(row.Hero, row.ProfileName,
            row.Profile + "\niterations=500\nthreads=8\nseed=99\nincoming_damage=false\ndungeon=Other\ntime_limit=60\npull.1=/duration=10\npull.1+=/boss.1,name=Dummy,hit_points=100\n");
        var plan = new BalancePlan(Settings with { TargetError = 0.5 }, [entry]);

        var sim = plan.SimProfileOf(entry);

        Assert.Equal(3, sim.Settings.Iterations);
        Assert.Equal(7, sim.Settings.FirstSeed);
        Assert.Equal(1, sim.Settings.DegreeOfParallelism);
        Assert.Equal(0.5, sim.Settings.TargetError);
        Assert.Equal(DefaultDungeons.DefaultName, sim.Settings.Dungeon!.Name);
        Assert.Equal(GameHeroData.ByName(row.Hero)!.Role is Role.Tank or Role.Healer, sim.Settings.IncomingDamage);
    }

    [Fact]
    public void A_Replacement_Replaces_Its_Heros_Entry_And_A_Later_One_Replaces_An_Earlier_One()
    {
        var rows = BalanceFixture.Report.Rows;
        string hero = rows[0].Hero;
        var first = new BalanceEntry(hero, "First", BalanceFixture.EntryOf(rows[0]).ProfileText);
        var second = new BalanceEntry(hero.ToLowerInvariant(), "Second", BalanceFixture.EntryOf(rows[0]).ProfileText);

        var plan = BalancePlan.For(Settings, [first, second]);

        Assert.Equal(Catalog.Heroes.Count, plan.Entries.Count);
        var replaced = Assert.Single(plan.Entries, e => e.Hero.Equals(hero, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(hero, replaced.Hero);
        Assert.Equal("Second", replaced.ProfileName);
        Assert.All(plan.Entries.Where(e => e != replaced), e => Assert.Equal(BalanceProfiles.ProfileName, e.ProfileName));
    }

    [Fact]
    public void A_Replacement_Of_A_Hero_Outside_The_Catalog_Is_Refused()
    {
        var entry = BalanceFixture.Entries[0] with { Hero = "Nobody" };

        Assert.Throws<SimEngineException>(() => BalancePlan.For(Settings, [entry]));
    }

    [Fact]
    public void A_Profile_Of_Another_Hero_Is_Refused()
    {
        var entries = BalanceFixture.Entries;
        var entry = entries[0] with { ProfileText = entries[1].ProfileText };
        var plan = new BalancePlan(Settings, [entry]);

        Assert.Throws<SimEngineException>(() => plan.SimProfileOf(entry));
    }
}
