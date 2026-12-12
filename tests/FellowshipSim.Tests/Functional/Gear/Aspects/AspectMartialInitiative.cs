using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class AspectMartialInitiative
{
    [Theory]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 1, 0.10)]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 2, 0.18)]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 3, 0.25)]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 4, 0.32)]
    [InlineData("Ardeos", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 4, 0.32)]
    [InlineData("Elarion", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 4, 0.32)]
    [InlineData("Gunde", FatedStrike.AbilityId, "Fated Strike", 60.0, 4, 0.32)]
    [InlineData("Mara", FatedStrike.AbilityId, "Fated Strike", 60.0, 4, 0.32)]
    [InlineData("Tariq", FatedStrike.AbilityId, "Fated Strike", 60.0, 4, 0.32)]
    public void Martial_Initiative_Weapon_Ability_Gives_10_Percent_Main_Stat_For_A_Share_Of_Its_Cooldown(string hero, int weaponId,
        string weapon, double cooldown, int rank, double share)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: weaponId, augmentations: [new(MartialInitiative.AspectId, rank)]);
        var plainMainStat = fight.MainStat();

        fight.Cast(weapon);
        var end = fight.CompletedAt(weapon) + share * cooldown;

        using var check = new Checks(fight);
        check.Ratio(1.1, fight.MainStat() / plainMainStat);
        fight.WaitUntil(end - 0.1);
        check.True(fight.Has(MartialInitiative.Buff));
        fight.WaitUntil(end + 0.1);
        check.False(fight.Has(MartialInitiative.Buff));
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Ice Blitz")]
    [InlineData("Wrath of Winter")]
    public void Only_The_Weapon_Ability_Gives_Martial_Initiative(string ability)
    {
        var fight = StepFights.Of("Rime", weaponAbilityId: IciclesOfAnzhyr.AbilityId, augmentations: [new(MartialInitiative.AspectId, 4)]);
        fight.FillResources();

        fight.Cast(ability);

        Assert.False(fight.Has(MartialInitiative.Buff));
    }
}
