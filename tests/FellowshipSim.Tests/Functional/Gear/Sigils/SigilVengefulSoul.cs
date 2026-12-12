using FellowshipSim.Core.Customization.Sigils;

namespace FellowshipSim.Tests.Functional;

public class SigilVengefulSoul
{
    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.03)]
    [InlineData("Rime", "Frost Bolt", 2, 0.051)]
    [InlineData("Rime", "Frost Bolt", 3, 0.072)]
    [InlineData("Rime", "Frost Bolt", 4, 0.093)]
    [InlineData("Ardeos", "Infernal Wave", 4, 0.093)]
    [InlineData("Elarion", "Focused Shot", 4, 0.093)]
    [InlineData("Gunde", "Double Strike", 4, 0.093)]
    [InlineData("Mara", "Skittering Blades", 4, 0.093)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.093)]
    public void Vengeful_Soul_Critical_Strikes_Give_Main_Stat_For_8_Seconds(string hero, string ability, int rank, double bonus)
    {
        var fight = StepFights.Of(hero, augmentations: [new(VengefulSoul.SigilId, rank)]);
        fight.ForceProcs(key => key == VengefulSoul.ProcKey ? true : null);
        var plainMainStat = fight.MainStat();
        fight.FillResources();

        fight.Cast(ability, crit: true);
        fight.Wait(1);
        var start = fight.Damage(ability).Last().Time.TotalSeconds;

        using var check = new Checks(fight);
        check.Ratio(1 + bonus, fight.MainStat() / plainMainStat);
        fight.WaitUntil(start + 8 - 0.1);
        check.True(fight.Has(VengefulSoul.Buff));
        fight.WaitUntil(start + 8 + 0.1);
        check.False(fight.Has(VengefulSoul.Buff));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vengeful_Soul_Rolls_On_Critical_Strikes_Only(bool crit)
    {
        var fight = StepFights.Of("Rime", augmentations: [new(VengefulSoul.SigilId, 1)]);
        var procs = fight.ForceProcs(key => key == VengefulSoul.ProcKey ? false : null);

        fight.Cast("Frost Bolt", crit: crit);
        fight.Wait(1);

        Assert.Equal(crit, procs.ChancesOf(VengefulSoul.ProcKey).Count > 0);
    }
}
