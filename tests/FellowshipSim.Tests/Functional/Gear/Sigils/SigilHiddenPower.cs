using FellowshipSim.Core.Customization.Sigils;

namespace FellowshipSim.Tests.Functional;

public class SigilHiddenPower
{
    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.072)]
    [InlineData("Rime", "Frost Bolt", 2, 0.128)]
    [InlineData("Rime", "Frost Bolt", 3, 0.184)]
    [InlineData("Rime", "Frost Bolt", 4, 0.24)]
    [InlineData("Ardeos", "Infernal Wave", 4, 0.24)]
    [InlineData("Elarion", "Focused Shot", 4, 0.24)]
    [InlineData("Gunde", "Double Strike", 4, 0.24)]
    [InlineData("Mara", "Skittering Blades", 4, 0.24)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.24)]
    public void Five_Hidden_Power_Stacks_Give_Power_Revealed_For_15_Seconds(string hero, string ability, int rank, double bonus)
    {
        var fight = StepFights.Of(hero, augmentations: [new(HiddenPower.SigilId, rank)]);
        fight.ForceProcs(key => key == HiddenPower.ProcKey ? true : null);
        var plainMainStat = fight.MainStat();

        for (var cast = 0; cast < 5; cast++) fight.CastWhenReady(ability);
        var start = fight.CompletedAt(ability);

        using var check = new Checks(fight);
        check.Equal(0, fight.Stacks(HiddenPower.Stack));
        check.Ratio(1 + bonus, fight.MainStat() / plainMainStat);
        fight.WaitUntil(start + 15 - 0.1);
        check.Ratio(1 + bonus, fight.MainStat() / plainMainStat);
        fight.WaitUntil(start + 15 + 0.1);
        check.Ratio(1.0, fight.MainStat() / plainMainStat);
    }

    [Fact]
    public void A_Hidden_Power_Stack_Lasts_60_Seconds()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(HiddenPower.SigilId, 1)]);
        var rolls = 0;
        fight.ForceProcs(key => key == HiddenPower.ProcKey ? rolls++ == 0 : null);

        fight.Cast("Frost Bolt");
        var start = fight.CompletedAt("Frost Bolt");

        fight.WaitUntil(start + 60 - 0.1);
        Assert.Equal(1, fight.Stacks(HiddenPower.Stack));
        fight.WaitUntil(start + 60 + 0.1);
        Assert.Equal(0, fight.Stacks(HiddenPower.Stack));
    }

    [Theory]
    [InlineData("Ice Blitz")]
    [InlineData("Frigid Winds")]
    public void Any_Ability_Can_Give_A_Hidden_Power_Stack(string ability)
    {
        var fight = StepFights.Of("Rime", augmentations: [new(HiddenPower.SigilId, 1)]);
        fight.ForceProcs(key => key == HiddenPower.ProcKey ? true : null);

        fight.Cast(ability);

        Assert.Equal(1, fight.Stacks(HiddenPower.Stack));
    }

    [Fact]
    public void No_Hidden_Power_Stack_While_Power_Revealed_Is_Up()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(HiddenPower.SigilId, 1)]);
        fight.ForceProcs(key => key == HiddenPower.ProcKey ? true : null);

        for (var cast = 0; cast < 5; cast++) fight.Cast("Frost Bolt");
        var start = fight.CompletedAt("Frost Bolt");

        fight.Cast("Frost Bolt");
        Assert.Equal(0, fight.Stacks(HiddenPower.Stack));
        fight.WaitUntil(start + 15 + 0.1);
        fight.Cast("Frost Bolt");
        Assert.Equal(1, fight.Stacks(HiddenPower.Stack));
    }

    [Fact]
    public void The_First_Roll_After_Power_Revealed_Counts_The_Time_Since_The_Roll_That_Gave_It()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(HiddenPower.SigilId, 1)]);
        var procs = fight.ForceProcs(key => key == HiddenPower.ProcKey ? true : null);

        for (var cast = 0; cast < 5; cast++) fight.Cast("Frost Bolt");
        var lastRoll = fight.CompletedAt("Frost Bolt");
        do fight.Cast("Frost Bolt");
        while (fight.Seconds() < lastRoll + 15 + 0.1);
        var firstAfter = fight.CompletedAt("Frost Bolt");

        var chances = procs.ChancesOf(HiddenPower.ProcKey);

        using var check = new Checks(fight);
        check.Equal(6, chances.Count, what: "rolls: 5, none during Power Revealed, 1 after");
        check.Ratio(HiddenPower.SigilProcsPerMinute * (firstAfter - lastRoll) / 60, chances[5]);
        check.True(chances[5] > 5 * chances[4], "far above an ordinary roll's chance");
    }
}
