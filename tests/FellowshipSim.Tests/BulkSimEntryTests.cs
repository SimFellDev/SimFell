using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine;
using FellowshipSim.Engine.BulkSim;

namespace FellowshipSim.Tests;

public class BulkSimEntryTests
{
    [Fact]
    public void An_Entrys_Sim_Is_Its_Profile_Texts_Sim_Profile()
    {
        var entries = BulkSimFixture.Entries;
        Assert.NotEmpty(entries);

        Assert.All(entries, entry => Assert.Equal(SimProfile.Parse(entry.Profile).Format(), entry.Sim().Format()));
    }

    [Fact]
    public void The_Last_Line_Of_A_Setting_Is_The_Entrys_Setting()
    {
        var row = BulkSimFixture.Report.Rows[0];
        var entry = BulkSimFixture.EntryOf(row, "iterations=3\nseed=7\nthreads=1\ntarget_error=0.5\n");

        var settings = entry.Sim().Settings;

        Assert.Equal(3, settings.Iterations);
        Assert.Equal(7, settings.FirstSeed);
        Assert.Equal(1, settings.DegreeOfParallelism);
        Assert.Equal(0.5, settings.TargetError);
        Assert.Equal(SimProfile.Parse(row.Profile).Settings.Dungeon!.Format(), settings.Dungeon!.Format());
    }

    [Fact]
    public void An_Entry_Has_The_Hero_Of_Its_Profile_Under_The_Catalogs_Name()
    {
        foreach (var row in BulkSimFixture.Report.Rows)
        {
            string hero = BulkSimEntry.HeroOf(BulkSimFixture.EntryOf(row).Sim())!;

            Assert.Equal(row.Hero, hero);
            Assert.Contains(hero, Catalog.Heroes.Keys);
        }
    }

    [Theory]
    [InlineData("iterations=many")]
    [InlineData("nobody=\"x\"")]
    [InlineData("")]
    public void A_Profile_With_A_Problem_Is_Refused(string profile)
    {
        Assert.Throws<SimEngineException>(() => new BulkSimEntry(profile).Sim());
    }

    [Fact]
    public void A_Damage_Heros_Profile_With_Incoming_Damage_Is_Refused()
    {
        var damage = BulkSimFixture.Report.Rows.First(r => r.Role == Role.Dps);

        Assert.Throws<SimEngineException>(() => BulkSimFixture.EntryOf(damage, "incoming_damage=true\n").Sim());
    }
}
