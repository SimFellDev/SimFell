using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class BalanceProfilesTests
{
    public static TheoryData<string> CatalogHeroes
    {
        get
        {
            var heroes = new TheoryData<string>();
            foreach (string hero in Catalog.Heroes.Keys) heroes.Add(hero);
            return heroes;
        }
    }

    [Fact]
    public void The_Heroes_Are_The_Catalogs_Heroes()
    {
        Assert.Equal(
            Catalog.Heroes.Keys.Order(StringComparer.OrdinalIgnoreCase),
            BalanceProfiles.Heroes.Order(StringComparer.OrdinalIgnoreCase),
            StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_Hero_Outside_The_Catalog_Has_No_Profile()
    {
        Assert.Null(BalanceProfiles.Read("Nobody"));
    }

    [Theory]
    [MemberData(nameof(CatalogHeroes))]
    public void A_Profile_Has_No_Problems_And_An_Action_List(string hero)
    {
        string text = BalanceProfiles.Read(hero) ?? throw new Xunit.Sdk.XunitException($"{hero} has no balance profile");

        Assert.Empty(SimProfile.Problems(text));
        var profile = SimProfile.Parse(text).Profile;
        Assert.Equal(BalanceProfiles.ProfileName, profile.Build.Name);
        Assert.Equal(hero, profile.Build.Hero, StringComparer.OrdinalIgnoreCase);
        Assert.NotEmpty(profile.ActionList);
        Assert.DoesNotContain("#", text);
    }

    [Theory]
    [MemberData(nameof(CatalogHeroes))]
    public async Task A_Profile_Sims_10_Iterations_Of_The_Default_Dungeon(string hero)
    {
        var role = GameHeroData.ByName(hero)!.Role;
        string incoming = role is Role.Tank or Role.Healer ? "incoming_damage=true\n" : "";
        string text = BalanceProfiles.Read(hero)! + "\n" + DefaultDungeons.Read(DefaultDungeons.DefaultName)
            + "\niterations=10\nthreads=1\nseed=1\n" + incoming;
        var sim = SimProfile.Parse(text);

        var result = await new LocalSimEngine().SimulateAsync(sim.Profile, sim.Settings);

        Assert.Equal(10, result.Iterations);
        Assert.True(result.MeanDps > 0, $"{hero} did no damage");
    }
}
