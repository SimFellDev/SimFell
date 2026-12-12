using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Tests.Functional;

public class RelicDragonboneDice
{
    [Theory]
    [InlineData("Rime", "Frost Bolt")]
    [InlineData("Ardeos", "Infernal Wave")]
    [InlineData("Elarion", "Focused Shot")]
    [InlineData("Gunde", "Double Strike")]
    [InlineData("Mara", "Skittering Blades")]
    [InlineData("Tariq", "Heavy Strike")]
    public void Dragonbone_Dice_Critical_Strikes_Give_18_Percent_Main_Stat_For_14_Seconds(string hero, string ability)
    {
        var fight = StepFights.Of(hero, relics: [DragonboneDice.RelicItemId]);
        fight.ForceProcs(key => key == DragonboneDice.ProcKey ? true : null);
        var plainMainStat = fight.MainStat();
        fight.FillResources();

        fight.Cast(ability, crit: true);
        fight.Wait(1);
        var start = fight.Damage(ability).Last().Time.TotalSeconds;

        using var check = new Checks(fight);
        check.Ratio(1.18, fight.MainStat() / plainMainStat);
        fight.WaitUntil(start + 14 - 0.1);
        check.True(fight.Has(DragonboneDice.Buff));
        fight.WaitUntil(start + 14 + 0.1);
        check.False(fight.Has(DragonboneDice.Buff));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dragonbone_Dice_Rolls_On_Critical_Strikes_Only(bool crit)
    {
        var fight = StepFights.Of("Rime", relics: [DragonboneDice.RelicItemId]);
        var procs = fight.ForceProcs(key => key == DragonboneDice.ProcKey ? false : null);

        fight.Cast<FrostBolt>(crit: crit);
        fight.Wait(1);

        Assert.Equal(crit, procs.ChancesOf(DragonboneDice.ProcKey).Count > 0);
    }
}
