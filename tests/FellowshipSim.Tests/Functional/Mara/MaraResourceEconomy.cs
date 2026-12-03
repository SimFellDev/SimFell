using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Tests.Functional;

public class MaraResourceEconomy
{
    private const double Tolerance = 0.01;

    [Fact]
    public void Mara_Starts_With_200_Energy_And_No_Combo_Points()
    {
        var f = StepFights.Mara();

        using var check = new Checks(f);
        check.Equal(200, f.Amount(Mara.Energy), Tolerance);
        check.Equal(0, f.Amount(Mara.ComboPoints), Tolerance);
    }

    [Theory]
    [InlineData("Backstab", 20, 2)]
    [InlineData("Skittering Blades", 35, 1)]
    [InlineData("Widow's Bite", 0, 4)]
    public void Generators_Cost_Energy_And_Build_Combo_Points(string ability, double energy, double points)
    {
        var f = StepFights.Mara();

        f.Cast(ability);

        using var check = new Checks(f);
        check.Equal(energy, f.Spends("Energy").Sum(spend => spend.Value), Tolerance);
        check.Equal(points, f.Amount(Mara.ComboPoints), Tolerance);
    }

    [Fact]
    public void Skittering_Blades_Builds_A_Combo_Point_Per_Enemy_Hit()
    {
        var f = StepFights.Mara(enemies: 3);

        f.Cast<SkitteringBlades>();

        Assert.Equal(3, f.Amount(Mara.ComboPoints), Tolerance);
    }

    [Theory]
    [InlineData("Backstab", 3)]
    [InlineData("Skittering Blades", 2)]
    [InlineData("Widow's Bite", 6)]
    public void A_Crit_Builds_One_More_Combo_Point_Per_Hit(string ability, double points)
    {
        var f = StepFights.Mara(crit: 1.0);

        f.Cast(ability);

        Assert.Equal(points, f.Amount(Mara.ComboPoints), Tolerance);
    }

    [Fact]
    public void Widows_Bite_Generates_30_Energy()
    {
        var f = StepFights.Mara();
        f.Set(Mara.Energy, 100);

        f.Cast<WidowsBite>();

        Assert.Equal(30, f.Gains("Energy").Sum(gain => gain.Value), Tolerance);
    }

    [Fact]
    public void Combo_Points_Stop_At_6()
    {
        var f = StepFights.Mara();

        f.Cast<WidowsBite>();
        f.Cast<WidowsBite>();
        f.Cast<WidowsBite>();

        Assert.Equal(6, f.Amount(Mara.ComboPoints), Tolerance);
    }

    [Fact]
    public void An_Ability_Needs_Its_Energy()
    {
        var f = StepFights.Mara();

        using var check = new Checks(f);
        f.Set(Mara.Energy, 19);
        check.False(f.TryCast<Backstab>().Succeeded);
        f.Set(Mara.Energy, 20);
        check.True(f.TryCast<Backstab>().Succeeded);
    }

    [Theory]
    [InlineData("Queen's Fang", 40)]
    [InlineData("Arachnid Assault", 45)]
    [InlineData("Hemorrhaging Strike", 20)]
    public void Finishers_Spend_Every_Combo_Point_And_Their_Energy(string ability, double energy)
    {
        var f = StepFights.Mara();
        f.Set(Mara.ComboPoints, 4);

        f.Cast(ability);

        using var check = new Checks(f);
        check.Equal(energy, f.Spends("Energy").Sum(spend => spend.Value), Tolerance);
        check.Equal(4, f.Spends("Combo Points").Sum(spend => spend.Value), Tolerance);
        check.Equal(0, f.Amount(Mara.ComboPoints), Tolerance);
    }

    [Theory]
    [InlineData("Queen's Fang")]
    [InlineData("Arachnid Assault")]
    [InlineData("Hemorrhaging Strike")]
    public void A_Finisher_Needs_A_Combo_Point(string ability)
    {
        var noPointScenario = StepFights.Mara();
        noPointScenario.Set(Mara.ComboPoints, 0);

        var onePointScenario = StepFights.Mara();
        onePointScenario.Set(Mara.ComboPoints, 1);

        Assert.False(noPointScenario.TryCast(ability).Succeeded);
        Assert.True(onePointScenario.TryCast(ability).Succeeded);
    }

    private static double RegeneratedIn(double haste, double seconds, Action<StepDriver>? prepare = null)
    {
        var f = StepFights.Mara(haste);
        f.Set(Mara.Energy, 0);
        prepare?.Invoke(f);
        WaitReading(f, seconds);
        return f.MaraOf().EnergyAt(f.Now);
    }

    private static void WaitReading(StepDriver f, double seconds)
    {
        var end = f.Now + SimTime.FromSeconds(seconds);
        while (f.Now < end) f.Wait(0.01);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Energy_Regenerates_15_Per_Second_Times_1_Plus_Haste(double haste)
    {
        AssertRatio(75 * (1 + haste), RegeneratedIn(haste, 5));
    }

    [Fact]
    public void Energy_Stops_At_200()
    {
        var f = StepFights.Mara();
        f.Set(Mara.Energy, 190);

        WaitReading(f, 10);

        Assert.Equal(200, f.MaraOf().EnergyAt(f.Now), Tolerance);
    }

    [Fact]
    public void Maiden_Of_Death_Raises_Energy_Regeneration_By_20_Percent()
    {
        double maidenEnergy = RegeneratedIn(0, 5, f => f.Cast<MaidenOfDeath>());
        double plainEnergy = RegeneratedIn(0, 5);

        AssertRatio(1.2, maidenEnergy / plainEnergy, 0.01);
    }

    [Fact]
    public void Predators_Rush_Raises_Energy_Regeneration_By_20_Percent()
    {
        var rushScenario = StepFights.Mara();

        rushScenario.Cast<BroodingShadows>();
        rushScenario.Cast<WidowsBite>();
        rushScenario.Set(Mara.Energy, 0);
        WaitReading(rushScenario, 5);
        double rushEnergy = rushScenario.MaraOf().EnergyAt(rushScenario.Now);

        AssertRatio(1.2, rushEnergy / RegeneratedIn(0, 5), 0.02);
    }

    [Fact]
    public void Maiden_Of_Death_And_Predators_Rush_Multiply()
    {
        var f = StepFights.Mara();

        f.Cast<MaidenOfDeath>();
        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>();
        f.Set(Mara.Energy, 0);
        WaitReading(f, 5);
        double bothEnergy = f.MaraOf().EnergyAt(f.Now);

        AssertRatio(1.2 * 1.2, bothEnergy / RegeneratedIn(0, 5), 0.02);
    }

    [Fact]
    public void Each_Hemorrhage_Tick_Gives_2_Energy()
    {
        var f = StepFights.Mara();
        f.Set(Mara.ComboPoints, 6);

        f.Cast<HemorrhagingStrike>();
        f.Set(Mara.Energy, 0);
        f.Wait(12.5);
        int ticks = f.Damage("Hemorrhage").Count;

        using var check = new Checks(f);
        check.Equal(4, ticks);
        check.Equal(ticks, f.Gains("Energy").Count(gain => Math.Abs(gain.Value - 2) < Tolerance));
    }

    [Fact]
    public void Efficient_Killer_Generates_1_Energy_Per_Combo_Point_Spent()
    {
        var f = StepFights.Mara(talents: [EfficientKiller.TalentId]);
        f.Set(Mara.Energy, 100);
        f.Set(Mara.ComboPoints, 5);

        f.Cast<QueensFang>();

        Assert.Contains(f.Gains("Energy"), gain => Math.Abs(gain.Value - 5) < Tolerance);
    }

    private static readonly string[] PoisonHits =
        ["Seething Poison", "Volatile Poison", "Caustic Poison", "Corrosive Spill", "Seething Burst", "Hemotoxin", "Vexira's Venom"];

    private static (StepDriver Fight, ForcedProcs Rolls) PoisonFight(string source)
    {
        int[] talents = source switch
        {
            "Corrosive Spill" => [VenomousDelight.TalentId, CorrosiveSpill.TalentId],
            "Seething Burst" => [VenomousDelight.TalentId, SeethingBurst.TalentId],
            "Hemotoxin" or "Hemotoxin burst" => [VenomousDelight.TalentId, Hemotoxin.TalentId],
            _ => [VenomousDelight.TalentId],
        };
        int enemies = source is "Volatile Poison" or "Seething Burst" or "Corrosive Spill" or "Hemotoxin burst" ? 3 : 1;
        var f = StepFights.Mara(enemies: enemies, talents: talents,
            legendaries: source == "Vexira's Venom" ? [VexirasVenom.LegsItemId] : null);
        var rolls = f.ForceProcs(key => key switch
        {
            VenomousDelight.ProcKey => false,
            CorrosiveSpill.ProcKey or SeethingBurst.ProcKey or Hemotoxin.ProcKey => true,
            _ => null,
        });

        switch (source)
        {
            case "Seething Poison" or "Seething Burst":
                f.Cast<BroodingShadows>();
                f.Cast<WidowsBite>();
                break;
            case "Caustic Poison":
                f.Cast<BroodingShadows>();
                f.Cast<StealthBackstab>();
                break;
            case "Volatile Poison":
                f.Cast<BroodingShadows>();
                f.Cast<StealthSkitteringBlades>();
                break;
            case "Corrosive Spill":
                f.Set(Mara.ComboPoints, 3);
                f.Cast<QueensFang>();
                break;
            case "Hemotoxin":
                f.Cast<Backstab>();
                break;
            case "Hemotoxin burst":
                f.Cast<Backstab>();
                f.Set(Mara.ComboPoints, 1);
                f.Cast<HemorrhagingStrike>();
                break;
            case "Vexira's Venom":
                f.Set(Mara.ComboPoints, 3);
                f.Cast<QueensFang>(crit: true);
                break;
        }
        f.Wait(10);
        return (f, rolls);
    }

    [Theory]
    [InlineData("Seething Poison")]
    [InlineData("Caustic Poison")]
    [InlineData("Volatile Poison")]
    [InlineData("Corrosive Spill")]
    [InlineData("Seething Burst")]
    [InlineData("Hemotoxin")]
    [InlineData("Hemotoxin burst")]
    [InlineData("Vexira's Venom")]
    public void Venomous_Delight_Rolls_At_10_Percent_On_Every_Poison_Hit(string source)
    {
        var (f, rolls) = PoisonFight(source);
        int poisonHits = f.AllDamage().Count(hit => PoisonHits.Contains(hit.Name) && hit.Value > 0);
        var chances = rolls.ChancesOf(VenomousDelight.ProcKey);

        using var check = new Checks(f);
        check.True(poisonHits > 0, $"{source} deals damage");
        check.Equal(poisonHits, chances.Count, what: "Venomous Delight rolls");
        foreach (double chance in chances) check.Equal(0.1, chance, what: "a Venomous Delight roll's chance");
    }

    [Fact]
    public void A_Venomous_Delight_Proc_Gives_10_Energy()
    {
        var f = StepFights.Mara(talents: [VenomousDelight.TalentId]);
        f.ForceProcs(key => key == VenomousDelight.ProcKey ? true : null);

        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>();
        f.Set(Mara.Energy, 100);
        f.Wait(2.5);

        Assert.Contains(f.Gains("Energy"), gain => Math.Abs(gain.Value - 10) < Tolerance);
    }

    [Fact]
    public void Venomous_Delight_Ignores_Bleeds()
    {
        var f = StepFights.Mara(talents: [VenomousDelight.TalentId]);
        var rolls = f.ForceProcs(key => key == VenomousDelight.ProcKey ? false : null);
        f.Set(Mara.ComboPoints, 2);

        f.Cast<HemorrhagingStrike>();
        f.Wait(20);

        using var check = new Checks(f);
        check.True(f.Damage("Hemorrhage").Count > 0, "the bleed ticks");
        check.Equal(0, rolls.ChancesOf(VenomousDelight.ProcKey).Count, what: "Venomous Delight rolls");
    }

    [Fact]
    public void A_Spirit_Refund_Gives_Back_Combo_Points_Energy_And_A_Spirit_Point()
    {
        var f = StepFights.Mara(spirit: 0.2);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.Set(Mara.ComboPoints, 6);
        f.Set(Mara.Energy, 100);

        f.Cast<QueensFang>();
        f.Wait(0.5);

        using var check = new Checks(f);
        check.Equal(6, f.Amount(Mara.ComboPoints), Tolerance);
        check.True(f.Gains("Energy").Any(gain => Math.Abs(gain.Value - 40) < Tolerance), "an Energy gain of 40");
        check.Equal(1, f.Amount(Hero.SpiritPoints), Tolerance);
    }

    [Fact]
    public void Generators_Do_Not_Roll_A_Spirit_Refund()
    {
        var f = StepFights.Mara(spirit: 0.2);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        f.Cast<Backstab>();
        f.Cast<WidowsBite>();

        using var check = new Checks(f);
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
        check.Equal(0, f.Amount(Hero.SpiritPoints), Tolerance);
    }
}
