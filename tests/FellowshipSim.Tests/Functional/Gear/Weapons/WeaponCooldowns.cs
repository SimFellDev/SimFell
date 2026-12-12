using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class WeaponCooldowns
{
    [Theory]
    [InlineData("Rime", Chronoshift.AbilityId, "Chronoshift", 180.0)]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0)]
    [InlineData("Rime", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    [InlineData("Rime", NaturesFury.AbilityId, "Nature's Fury", 60.0)]
    [InlineData("Ardeos", Chronoshift.AbilityId, "Chronoshift", 180.0)]
    [InlineData("Ardeos", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0)]
    [InlineData("Ardeos", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    [InlineData("Ardeos", NaturesFury.AbilityId, "Nature's Fury", 60.0)]
    [InlineData("Elarion", Chronoshift.AbilityId, "Chronoshift", 180.0)]
    [InlineData("Elarion", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0)]
    [InlineData("Elarion", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    [InlineData("Elarion", NaturesFury.AbilityId, "Nature's Fury", 60.0)]
    [InlineData("Gunde", FatedStrike.AbilityId, "Fated Strike", 60.0)]
    [InlineData("Gunde", SahrilsWrath.AbilityId, "Sahril's Wrath", 120.0)]
    [InlineData("Gunde", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    [InlineData("Mara", FatedStrike.AbilityId, "Fated Strike", 60.0)]
    [InlineData("Mara", SahrilsWrath.AbilityId, "Sahril's Wrath", 120.0)]
    [InlineData("Mara", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    [InlineData("Tariq", FatedStrike.AbilityId, "Fated Strike", 60.0)]
    [InlineData("Tariq", SahrilsWrath.AbilityId, "Sahril's Wrath", 120.0)]
    [InlineData("Tariq", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    public void A_Weapon_Abilitys_Cooldown_Is_Not_Shortened_By_Haste_Or_Cooldown_Recovery(string hero, int weaponId, string weapon,
        double cooldown)
    {
        var fight = StepFights.Of(hero, haste: 0.5, weaponAbilityId: weaponId);

        fight.Cast(weapon);
        var end = fight.CompletedAt(weapon) + cooldown;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(weapon));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(weapon));
    }

    [Theory]
    [InlineData("Rime", Chronoshift.AbilityId, "Chronoshift", 180.0)]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0)]
    [InlineData("Rime", VoidbringersTouch.AbilityId, "Voidbringer's Touch", 90.0)]
    [InlineData("Rime", NaturesFury.AbilityId, "Nature's Fury", 60.0)]
    [InlineData("Gunde", FatedStrike.AbilityId, "Fated Strike", 60.0)]
    [InlineData("Gunde", SahrilsWrath.AbilityId, "Sahril's Wrath", 120.0)]
    public void Blessing_Of_The_Commander_Shortens_A_Weapon_Abilitys_Cooldown(string hero, int weaponId, string weapon, double cooldown)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: weaponId, gemPower: new() { [GemColor.Emerald] = 1500 });

        fight.Cast(weapon);
        var end = fight.CompletedAt(weapon) + cooldown * (1 - 0.12);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(weapon));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(weapon));
    }

    [Theory]
    [InlineData("Rime", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", "Ice Comet")]
    [InlineData("Ardeos", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", "Searing Blaze")]
    [InlineData("Elarion", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", "Multishot")]
    [InlineData("Rime", VoidbringersTouch.AbilityId, "Voidbringer's Touch", "Ice Comet")]
    [InlineData("Ardeos", VoidbringersTouch.AbilityId, "Voidbringer's Touch", "Searing Blaze")]
    [InlineData("Elarion", VoidbringersTouch.AbilityId, "Voidbringer's Touch", "Multishot")]
    [InlineData("Gunde", VoidbringersTouch.AbilityId, "Voidbringer's Touch", "Double Strike")]
    [InlineData("Mara", VoidbringersTouch.AbilityId, "Voidbringer's Touch", "Skittering Blades")]
    [InlineData("Tariq", VoidbringersTouch.AbilityId, "Voidbringer's Touch", "Heavy Strike")]
    [InlineData("Gunde", SahrilsWrath.AbilityId, "Sahril's Wrath", "Double Strike")]
    [InlineData("Mara", SahrilsWrath.AbilityId, "Sahril's Wrath", "Skittering Blades")]
    [InlineData("Tariq", SahrilsWrath.AbilityId, "Sahril's Wrath", "Heavy Strike")]
    public void A_Weapon_Ability_Can_Be_Cast_During_The_Global_Cooldown(string hero, int weaponId, string weapon, string instant)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: weaponId);
        fight.FillResources();

        fight.StartCast(fight.Ability(instant));

        using var check = new Checks(fight);
        check.False(fight.IsFree);
        check.True(fight.TryCast(weapon).Succeeded);
    }
}
