using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class SigilInspiredAllegiance
{
    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 6)]
    [InlineData("Rime", "Frost Bolt", 2, 10)]
    [InlineData("Rime", "Frost Bolt", 3, 13)]
    [InlineData("Rime", "Frost Bolt", 4, 17)]
    [InlineData("Ardeos", "Infernal Wave", 4, 17)]
    [InlineData("Elarion", "Focused Shot", 4, 17)]
    [InlineData("Gunde", "Double Strike", 4, 17)]
    [InlineData("Mara", "Skittering Blades", 4, 17)]
    [InlineData("Tariq", "Heavy Strike", 4, 17)]
    public void Inspired_Allegiance_Gives_Haste_Rating_For_8_Seconds(string hero, string ability, int rank, double rating)
    {
        var fight = StepFights.Of(hero, augmentations: [new(InspiredAllegiance.SigilId, rank)]);
        fight.ForceProcs(key => key == InspiredAllegiance.ProcKey ? true : null);

        fight.Cast(ability);
        var start = fight.CompletedAt(ability);

        using var check = new Checks(fight);
        check.Equal(rating * 0.0016, fight.Haste());
        fight.WaitUntil(start + 8 - 0.1);
        check.True(fight.Has(InspiredAllegiance.Buff));
        fight.WaitUntil(start + 8 + 0.1);
        check.False(fight.Has(InspiredAllegiance.Buff));
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 1, 1.5)]
    [InlineData("Rime", "Frost Bolt", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 2, 4.0)]
    [InlineData("Rime", "Frost Bolt", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 3, 6.0)]
    [InlineData("Rime", "Frost Bolt", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 4, 8.0)]
    [InlineData("Ardeos", "Infernal Wave", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 4, 8.0)]
    [InlineData("Elarion", "Focused Shot", IciclesOfAnzhyr.AbilityId, "Icicles of An'zhyr", 40.0, 4, 8.0)]
    [InlineData("Gunde", "Double Strike", FatedStrike.AbilityId, "Fated Strike", 60.0, 4, 8.0)]
    [InlineData("Mara", "Skittering Blades", FatedStrike.AbilityId, "Fated Strike", 60.0, 4, 8.0)]
    [InlineData("Tariq", "Heavy Strike", FatedStrike.AbilityId, "Fated Strike", 60.0, 4, 8.0)]
    public void Inspired_Allegiance_Shortens_The_Weapon_Abilitys_Cooldown(string hero, string ability, int weaponId, string weapon,
        double cooldown, int rank, double seconds)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: weaponId, augmentations: [new(InspiredAllegiance.SigilId, rank)]);
        var armed = false;
        fight.ForceProcs(key => key == InspiredAllegiance.ProcKey ? armed : null);
        fight.FillResources();

        fight.Cast(weapon);
        armed = true;
        fight.Cast(ability);
        var end = fight.CompletedAt(weapon) + cooldown - seconds;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(weapon));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(weapon));
    }
}
