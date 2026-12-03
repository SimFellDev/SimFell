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
        var f = StepFights.Of(hero, relics: [DragonboneDice.RelicItemId]);
        f.ForceProcs(key => key == DragonboneDice.ProcKey ? true : null);
        double plainMainStat = f.MainStat();
        f.FillResources();

        f.Cast(ability, crit: true);
        f.Wait(1);
        double start = f.Damage(ability).Last().Time.TotalSeconds;

        using var check = new Checks(f);
        check.Ratio(1.18, f.MainStat() / plainMainStat);
        f.WaitUntil(start + 14 - 0.1);
        check.True(f.Has(DragonboneDice.Buff));
        f.WaitUntil(start + 14 + 0.1);
        check.False(f.Has(DragonboneDice.Buff));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dragonbone_Dice_Rolls_On_Critical_Strikes_Only(bool crit)
    {
        var f = StepFights.Of("Rime", relics: [DragonboneDice.RelicItemId]);
        var procs = f.ForceProcs(key => key == DragonboneDice.ProcKey ? false : null);

        f.Cast<FrostBolt>(crit: crit);
        f.Wait(1);

        Assert.Equal(crit, procs.ChancesOf(DragonboneDice.ProcKey).Count > 0);
    }
}
