using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public class AspectVisionsOfGrandeur
{
    private static StepDriver Fight(string hero, int weaponId, int rank)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: weaponId, augmentations: StepFights.Ranked(VisionsOfGrandeur.AspectId, rank));
        fight.Set(Hero.SpiritPoints, 0);
        return fight;
    }

    [Theory]
    [InlineData("Rime", Chronoshift.AbilityId, "Chronoshift", 180.0)]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0)]
    [InlineData("Rime", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    [InlineData("Rime", NaturesFury.AbilityId, "Nature's Fury", 60.0)]
    [InlineData("Gunde", FatedStrike.AbilityId, "Fated Strike", 60.0)]
    [InlineData("Gunde", SahrilsWrath.AbilityId, "Sahril's Wrath", 120.0)]
    public void Visions_Of_Grandeur_Weapon_Ability_Gives_Spirit_Points_By_Its_Cooldown(string hero, int weaponId, string weapon,
        double cooldown)
    {
        var plainScenario = Fight(hero, weaponId, rank: 0);
        var visionsScenario = Fight(hero, weaponId, rank: 1);

        plainScenario.Cast(weapon);
        visionsScenario.Cast(weapon);

        Assert.Equal(2.5 * cooldown / 30, visionsScenario.Amount(Hero.SpiritPoints) - plainScenario.Amount(Hero.SpiritPoints), 1e-9);
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Ice Blitz")]
    public void Only_The_Weapon_Ability_Gives_Visions_Of_Grandeurs_Spirit_Points(string ability)
    {
        var plainScenario = Fight("Rime", Chronoshift.AbilityId, rank: 0);
        var visionsScenario = Fight("Rime", Chronoshift.AbilityId, rank: 1);

        plainScenario.Cast(ability);
        visionsScenario.Cast(ability);

        Assert.Equal(plainScenario.Amount(Hero.SpiritPoints), visionsScenario.Amount(Hero.SpiritPoints), 1e-9);
    }

    [Theory]
    [InlineData("Rime", "Wrath of Winter", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 1, 0.25)]
    [InlineData("Rime", "Wrath of Winter", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 2, 0.50)]
    [InlineData("Rime", "Wrath of Winter", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 3, 0.75)]
    [InlineData("Ardeos", "Incinerate", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 1, 0.25)]
    [InlineData("Elarion", "Event Horizon", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 1, 0.25)]
    [InlineData("Gunde", "Bloodbound Spirit", FatedStrike.AbilityId, "Fated Strike", 60.0, 1, 0.25)]
    [InlineData("Mara", "Matriarch Macabre", FatedStrike.AbilityId, "Fated Strike", 60.0, 1, 0.25)]
    [InlineData("Tariq", "Raging Tempest", FatedStrike.AbilityId, "Fated Strike", 60.0, 1, 0.25)]
    public void Visions_Of_Grandeur_Ultimate_Takes_A_Share_Off_The_Weapon_Abilitys_Cooldown(string hero, string ultimate, int weaponId,
        string weapon, double cooldown, int rank, double share)
    {
        var fight = Fight(hero, weaponId, rank);

        fight.Cast(weapon);
        fight.FillResources();
        fight.Cast(ultimate);
        var end = fight.CompletedAt(weapon) + cooldown * (1 - share);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(weapon));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(weapon));
    }

    [Fact]
    public void Visions_Of_Grandeur_Rank_4_Ultimate_Makes_The_Weapon_Ability_Ready()
    {
        var fight = Fight("Rime", Chronoshift.AbilityId, rank: 4);

        fight.Cast("Chronoshift");
        fight.FillResources();
        fight.Cast("Wrath of Winter");

        Assert.True(fight.IsReady("Chronoshift"));
    }
}
