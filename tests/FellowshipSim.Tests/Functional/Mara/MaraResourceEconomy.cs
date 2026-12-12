using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Tests.Functional;

public class MaraResourceEconomy
{
    private readonly record struct PoisonFightRun(StepDriver Fight, ForcedProcs Rolls);

    private const double Tolerance = 0.01;

    [Fact]
    public void Mara_Starts_With_200_Energy_And_No_Combo_Points()
    {
        var fight = StepFights.Mara();

        using var check = new Checks(fight);
        check.Equal(200, fight.Amount(Mara.Energy), Tolerance);
        check.Equal(0, fight.Amount(Mara.ComboPoints), Tolerance);
    }

    [Theory]
    [InlineData("Backstab", 20, 2)]
    [InlineData("Skittering Blades", 35, 1)]
    [InlineData("Widow's Bite", 0, 4)]
    public void Generators_Cost_Energy_And_Build_Combo_Points(string ability, double energy, double points)
    {
        var fight = StepFights.Mara();

        fight.Cast(ability);

        using var check = new Checks(fight);
        check.Equal(energy, fight.Spends("Energy").Sum(spend => spend.Value), Tolerance);
        check.Equal(points, fight.Amount(Mara.ComboPoints), Tolerance);
    }

    [Fact]
    public void Skittering_Blades_Builds_A_Combo_Point_Per_Enemy_Hit()
    {
        var fight = StepFights.Mara(enemies: 3);

        fight.Cast<SkitteringBlades>();

        Assert.Equal(3, fight.Amount(Mara.ComboPoints), Tolerance);
    }

    [Theory]
    [InlineData("Backstab", 3)]
    [InlineData("Skittering Blades", 2)]
    [InlineData("Widow's Bite", 6)]
    public void A_Crit_Builds_One_More_Combo_Point_Per_Hit(string ability, double points)
    {
        var fight = StepFights.Mara(crit: 1.0);

        fight.Cast(ability);

        Assert.Equal(points, fight.Amount(Mara.ComboPoints), Tolerance);
    }

    [Fact]
    public void Widows_Bite_Generates_30_Energy()
    {
        var fight = StepFights.Mara();
        fight.Set(Mara.Energy, 100);

        fight.Cast<WidowsBite>();

        Assert.Equal(30, fight.Gains("Energy").Sum(gain => gain.Value), Tolerance);
    }

    [Fact]
    public void Combo_Points_Stop_At_6()
    {
        var fight = StepFights.Mara();

        fight.Cast<WidowsBite>();
        fight.Cast<WidowsBite>();
        fight.Cast<WidowsBite>();

        Assert.Equal(6, fight.Amount(Mara.ComboPoints), Tolerance);
    }

    [Fact]
    public void An_Ability_Needs_Its_Energy()
    {
        var fight = StepFights.Mara();

        using var check = new Checks(fight);
        fight.Set(Mara.Energy, 19);
        check.False(fight.TryCast<Backstab>().Succeeded);
        fight.Set(Mara.Energy, 20);
        check.True(fight.TryCast<Backstab>().Succeeded);
    }

    [Theory]
    [InlineData("Queen's Fang", 40)]
    [InlineData("Arachnid Assault", 45)]
    [InlineData("Hemorrhaging Strike", 20)]
    public void Finishers_Spend_Every_Combo_Point_And_Their_Energy(string ability, double energy)
    {
        var fight = StepFights.Mara();
        fight.Set(Mara.ComboPoints, 4);

        fight.Cast(ability);

        using var check = new Checks(fight);
        check.Equal(energy, fight.Spends("Energy").Sum(spend => spend.Value), Tolerance);
        check.Equal(4, fight.Spends("Combo Points").Sum(spend => spend.Value), Tolerance);
        check.Equal(0, fight.Amount(Mara.ComboPoints), Tolerance);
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
        var fight = StepFights.Mara(haste);
        fight.Set(Mara.Energy, 0);
        prepare?.Invoke(fight);
        WaitReading(fight, seconds);
        return fight.MaraOf().EnergyAt(fight.Now);
    }

    private static void WaitReading(StepDriver fight, double seconds)
    {
        var end = fight.Now + SimTime.FromSeconds(seconds);
        while (fight.Now < end) fight.Wait(0.01);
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
        var fight = StepFights.Mara();
        fight.Set(Mara.Energy, 190);

        WaitReading(fight, 10);

        Assert.Equal(200, fight.MaraOf().EnergyAt(fight.Now), Tolerance);
    }

    [Fact]
    public void Maiden_Of_Death_Raises_Energy_Regeneration_By_20_Percent()
    {
        var maidenEnergy = RegeneratedIn(0, 5, fight => fight.Cast<MaidenOfDeath>());
        var plainEnergy = RegeneratedIn(0, 5);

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
        var rushEnergy = rushScenario.MaraOf().EnergyAt(rushScenario.Now);

        AssertRatio(1.2, rushEnergy / RegeneratedIn(0, 5), 0.02);
    }

    [Fact]
    public void Maiden_Of_Death_And_Predators_Rush_Multiply()
    {
        var fight = StepFights.Mara();

        fight.Cast<MaidenOfDeath>();
        fight.Cast<BroodingShadows>();
        fight.Cast<WidowsBite>();
        fight.Set(Mara.Energy, 0);
        WaitReading(fight, 5);
        var bothEnergy = fight.MaraOf().EnergyAt(fight.Now);

        AssertRatio(1.2 * 1.2, bothEnergy / RegeneratedIn(0, 5), 0.02);
    }

    [Fact]
    public void Each_Hemorrhage_Tick_Gives_2_Energy()
    {
        var fight = StepFights.Mara();
        fight.Set(Mara.ComboPoints, 6);

        fight.Cast<HemorrhagingStrike>();
        fight.Set(Mara.Energy, 0);
        fight.Wait(12.5);
        var ticks = fight.Damage("Hemorrhage").Count;

        using var check = new Checks(fight);
        check.Equal(4, ticks);
        check.Equal(ticks, fight.Gains("Energy").Count(gain => Math.Abs(gain.Value - 2) < Tolerance));
    }

    [Fact]
    public void Efficient_Killer_Generates_1_Energy_Per_Combo_Point_Spent()
    {
        var fight = StepFights.Mara(talents: [EfficientKiller.TalentId]);
        fight.Set(Mara.Energy, 100);
        fight.Set(Mara.ComboPoints, 5);

        fight.Cast<QueensFang>();

        Assert.Contains(fight.Gains("Energy"), gain => Math.Abs(gain.Value - 5) < Tolerance);
    }

    private static readonly string[] PoisonHits =
        ["Seething Poison", "Volatile Poison", "Caustic Poison", "Corrosive Spill", "Seething Burst", "Hemotoxin", "Vexira's Venom"];

    private static PoisonFightRun PoisonFight(string source)
    {
        int[] talents = source switch
        {
            "Corrosive Spill" => [VenomousDelight.TalentId, CorrosiveSpill.TalentId],
            "Seething Burst" => [VenomousDelight.TalentId, SeethingBurst.TalentId],
            "Hemotoxin" or "Hemotoxin burst" => [VenomousDelight.TalentId, Hemotoxin.TalentId],
            _ => [VenomousDelight.TalentId],
        };
        var enemies = source is "Volatile Poison" or "Seething Burst" or "Corrosive Spill" or "Hemotoxin burst" ? 3 : 1;
        var fight = StepFights.Mara(enemies: enemies, talents: talents,
            legendaries: source == "Vexira's Venom" ? [VexirasVenom.LegsItemId] : null);
        var rolls = fight.ForceProcs(key => key switch
        {
            VenomousDelight.ProcKey => false,
            CorrosiveSpill.ProcKey or SeethingBurst.ProcKey or Hemotoxin.ProcKey => true,
            _ => null,
        });

        switch (source)
        {
            case "Seething Poison" or "Seething Burst":
                fight.Cast<BroodingShadows>();
                fight.Cast<WidowsBite>();
                break;
            case "Caustic Poison":
                fight.Cast<BroodingShadows>();
                fight.Cast<StealthBackstab>();
                break;
            case "Volatile Poison":
                fight.Cast<BroodingShadows>();
                fight.Cast<StealthSkitteringBlades>();
                break;
            case "Corrosive Spill":
                fight.Set(Mara.ComboPoints, 3);
                fight.Cast<QueensFang>();
                break;
            case "Hemotoxin":
                fight.Cast<Backstab>();
                break;
            case "Hemotoxin burst":
                fight.Cast<Backstab>();
                fight.Set(Mara.ComboPoints, 1);
                fight.Cast<HemorrhagingStrike>();
                break;
            case "Vexira's Venom":
                fight.Set(Mara.ComboPoints, 3);
                fight.Cast<QueensFang>(crit: true);
                break;
        }
        fight.Wait(10);
        return new PoisonFightRun(fight, rolls);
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
        var (fight, rolls) = PoisonFight(source);
        var poisonHits = fight.AllDamage().Count(hit => PoisonHits.Contains(hit.Name) && hit.Value > 0);
        var chances = rolls.ChancesOf(VenomousDelight.ProcKey);

        using var check = new Checks(fight);
        check.True(poisonHits > 0, $"{source} deals damage");
        check.Equal(poisonHits, chances.Count, what: "Venomous Delight rolls");
        foreach (var chance in chances) check.Equal(0.1, chance, what: "a Venomous Delight roll's chance");
    }

    [Fact]
    public void A_Venomous_Delight_Proc_Gives_10_Energy()
    {
        var fight = StepFights.Mara(talents: [VenomousDelight.TalentId]);
        fight.ForceProcs(key => key == VenomousDelight.ProcKey ? true : null);

        fight.Cast<BroodingShadows>();
        fight.Cast<WidowsBite>();
        fight.Set(Mara.Energy, 100);
        fight.Wait(2.5);

        Assert.Contains(fight.Gains("Energy"), gain => Math.Abs(gain.Value - 10) < Tolerance);
    }

    [Fact]
    public void Venomous_Delight_Ignores_Bleeds()
    {
        var fight = StepFights.Mara(talents: [VenomousDelight.TalentId]);
        var rolls = fight.ForceProcs(key => key == VenomousDelight.ProcKey ? false : null);
        fight.Set(Mara.ComboPoints, 2);

        fight.Cast<HemorrhagingStrike>();
        fight.Wait(20);

        using var check = new Checks(fight);
        check.True(fight.Damage("Hemorrhage").Count > 0, "the bleed ticks");
        check.Equal(0, rolls.ChancesOf(VenomousDelight.ProcKey).Count, what: "Venomous Delight rolls");
    }

    [Fact]
    public void A_Spirit_Refund_Gives_Back_Combo_Points_Energy_And_A_Spirit_Point()
    {
        var fight = StepFights.Mara(spirit: 0.2);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.Set(Mara.ComboPoints, 6);
        fight.Set(Mara.Energy, 100);

        fight.Cast<QueensFang>();
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(6, fight.Amount(Mara.ComboPoints), Tolerance);
        check.True(fight.Gains("Energy").Any(gain => Math.Abs(gain.Value - 40) < Tolerance), "an Energy gain of 40");
        check.Equal(1, fight.Amount(Hero.SpiritPoints), Tolerance);
    }

    [Fact]
    public void Generators_Do_Not_Roll_A_Spirit_Refund()
    {
        var fight = StepFights.Mara(spirit: 0.2);
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        fight.Cast<Backstab>();
        fight.Cast<WidowsBite>();

        using var check = new Checks(fight);
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
        check.Equal(0, fight.Amount(Hero.SpiritPoints), Tolerance);
    }
}
