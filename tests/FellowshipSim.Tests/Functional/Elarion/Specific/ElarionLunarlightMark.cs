using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Tests.Functional;

public class ElarionLunarlightMark
{
    [Theory]
    [InlineData(false, 0.25)]
    [InlineData(true, 0.5)]
    public void A_Hit_On_A_Marked_Enemy_Calls_Down_A_Salvo_25_Percent_Of_The_Time_And_A_Crit_50(bool crit, double chance)
    {
        var fight = StepFights.Elarion();
        var procs = fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? false : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);

        fight.Cast<FocusedShot>(crit: crit);

        Assert.Equal(chance, Assert.Single(procs.ChancesOf(LunarlightSalvo.ProcKey)), 1e-9);
    }

    [Theory]
    [InlineData("Focused Shot")]
    [InlineData("Celestial Shot")]
    [InlineData("Multishot")]
    [InlineData("Highwind Arrow")]
    [InlineData("Heartseeker Barrage")]
    [InlineData("Starfall Volley")]
    public void Every_Hit_Of_An_Ability_On_A_Marked_Enemy_Can_Call_Down_A_Salvo(string ability)
    {
        var fight = StepFights.Elarion();
        var procs = fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? false : null);
        fight.Set(Elarion.Focus, 100);
        fight.Apply(LunarlightMark.Debuff, stacks: LunarlightMark.Constants.MaxStacks, on: fight.Enemy);

        fight.Cast(ability);
        fight.Wait(10.0);

        var chances = procs.ChancesOf(LunarlightSalvo.ProcKey);

        using var check = new Checks(fight);
        check.True(fight.Damage(ability).Count > 0);
        check.Equal(fight.Damage(ability).Count, chances.Count);
        check.True(chances.All(chance => chance == 0.25));
    }

    [Theory]
    [InlineData(Kindling.SigilId, "Kindling")]
    [InlineData(AmethystSplinters.AspectId, "Amethyst Splinter")]
    public void Every_Tick_Of_Kindling_Or_Amethyst_Splinters_On_A_Marked_Enemy_Can_Call_Down_A_Salvo(int augmentation, string ticks)
    {
        var fight = StepFights.Elarion(augmentations: [new(augmentation, 1)]);
        var procs = fight.ForceProcs(key => key == Kindling.ProcKey ? true
            : key == LunarlightSalvo.ProcKey ? false
            : null);

        fight.Cast<FocusedShot>(crit: true);
        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);
        fight.Wait(10.0);

        var chances = procs.ChancesOf(LunarlightSalvo.ProcKey);
        var tickCount = fight.Damage(ticks).Count;

        using var check = new Checks(fight);
        check.True(tickCount > 0, "it ticks");
        check.Equal(tickCount, chances.Count, what: "salvo rolls: each tick's");
        check.True(chances.All(chance => chance == 0.25), "each tick at 25%");
    }

    [Fact]
    public void Shoot_Never_Calls_Down_A_Salvo()
    {
        var fight = StepFights.Elarion();
        var procs = fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);

        fight.Cast<Shoot>();

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage<Shoot>().Count);
        check.Equal(0, procs.ChancesOf(LunarlightSalvo.ProcKey).Count);
        check.Equal(0, fight.Damage("Lunarlight Salvo").Count);
    }

    [Fact]
    public void A_Hit_On_An_Unmarked_Enemy_Never_Calls_Down_A_Salvo()
    {
        var fight = StepFights.Elarion();
        var procs = fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);

        fight.Cast<FocusedShot>();

        using var check = new Checks(fight);
        check.Equal(0, procs.ChancesOf(LunarlightSalvo.ProcKey).Count);
        check.Equal(0, fight.Damage("Lunarlight Salvo").Count);

        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);
        fight.Cast<FocusedShot>();
        check.Equal(1, fight.Damage("Lunarlight Salvo").Count);
    }

    [Fact]
    public void Each_Salvo_Takes_One_Stack_Of_The_Mark()
    {
        var fight = StepFights.Elarion();
        fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 3, on: fight.Enemy);

        fight.Cast<FocusedShot>();

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage("Lunarlight Salvo").Count);
        check.Equal(2, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
    }

    [Fact]
    public void The_Mark_Is_Gone_When_A_Salvo_Takes_Its_Last_Stack()
    {
        var fight = StepFights.Elarion();
        fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);

        fight.Cast<FocusedShot>();

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage("Lunarlight Salvo").Count);
        check.False(fight.Has(LunarlightMark.Debuff, on: fight.Enemy));
    }

    [Fact]
    public void A_Salvo_Does_Not_Call_Down_Another_Salvo()
    {
        var fight = StepFights.Elarion();
        var procs = fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 3, on: fight.Enemy);

        fight.Cast<FocusedShot>();

        using var check = new Checks(fight);
        check.Equal(1, procs.ChancesOf(LunarlightSalvo.ProcKey).Count);
        check.Equal(1, fight.Damage("Lunarlight Salvo").Count);
    }

    [Fact]
    public void A_Celestial_Shot_Using_Celestial_Impetus_Can_Call_Down_A_Salvo_On_The_Marks_It_Applies()
    {
        var fight = StepFights.Elarion();
        fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);
        fight.Apply(CelestialShot.Impetus);

        fight.Cast<CelestialShot>();

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage("Lunarlight Salvo").Count);
        check.Equal(2, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
    }

    [Fact]
    public void A_Celestial_Shot_Can_Call_Down_A_Salvo_On_The_Marks_Its_Spirit_Refund_Applies()
    {
        var fight = StepFights.Elarion(spirit: 0.2);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc || key == LunarlightSalvo.ProcKey ? true : null);

        fight.Cast<CelestialShot>();

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage("Lunarlight Salvo").Count);
        check.Equal(4, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
    }
}
