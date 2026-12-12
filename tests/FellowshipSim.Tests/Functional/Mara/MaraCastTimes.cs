using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Tests.Functional;

public class MaraCastTimes
{
    [Theory]
    [InlineData("Backstab", 0.0)]
    [InlineData("Backstab", 0.2)]
    [InlineData("Backstab", 0.5)]
    [InlineData("Widow's Bite", 0.0)]
    [InlineData("Widow's Bite", 0.2)]
    [InlineData("Widow's Bite", 0.5)]
    [InlineData("Skittering Blades", 0.0)]
    [InlineData("Skittering Blades", 0.2)]
    [InlineData("Skittering Blades", 0.5)]
    [InlineData("Queen's Fang", 0.0)]
    [InlineData("Queen's Fang", 0.2)]
    [InlineData("Queen's Fang", 0.5)]
    [InlineData("Arachnid Assault", 0.0)]
    [InlineData("Arachnid Assault", 0.2)]
    [InlineData("Arachnid Assault", 0.5)]
    [InlineData("Hemorrhaging Strike", 0.0)]
    [InlineData("Hemorrhaging Strike", 0.2)]
    [InlineData("Hemorrhaging Strike", 0.5)]
    [InlineData("Stealth Backstab", 0.0)]
    [InlineData("Stealth Backstab", 0.2)]
    [InlineData("Stealth Backstab", 0.5)]
    [InlineData("Stealth Skittering Blades", 0.0)]
    [InlineData("Stealth Skittering Blades", 0.2)]
    [InlineData("Stealth Skittering Blades", 0.5)]
    public void Takes_The_1_Second_Global_Cooldown_Whatever_The_Haste(string ability, double haste)
    {
        var fight = StepFights.Mara(haste: haste);
        if (ability is "Queen's Fang" or "Arachnid Assault" or "Hemorrhaging Strike") fight.Set(Mara.ComboPoints, 3);

        if (ability is "Stealth Backstab" or "Stealth Skittering Blades") fight.Cast<BroodingShadows>();
        var start = fight.Seconds();

        fight.Cast(ability);

        AssertSeconds(1.0, fight.Seconds() - start, tolerance: 0.001);
    }

    [Theory]
    [InlineData("Brooding Shadows")]
    [InlineData("Maiden of Death")]
    [InlineData("Final Stratagem")]
    [InlineData("Matriarch Macabre")]
    public void Off_Global_Cooldown_Abilities_Take_No_Time(string ability)
    {
        var fight = StepFights.Mara(haste: 0.2);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast(ability);

        Assert.Equal(0, fight.Seconds());
    }

}
