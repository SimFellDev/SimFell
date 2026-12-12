using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Tests.Functional;

public class AspectDiamondStrike
{
    private const string Beam = "Diamond Strike";

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.72, 1.04)]
    [InlineData("Rime", "Frost Bolt", 2, 1.27, 1.04)]
    [InlineData("Rime", "Frost Bolt", 3, 1.82, 1.04)]
    [InlineData("Rime", "Frost Bolt", 4, 2.37, 1.04)]
    [InlineData("Ardeos", "Infernal Wave", 4, 2.37, 1.1)]
    [InlineData("Elarion", "Focused Shot", 4, 2.37, 1.08)]
    [InlineData("Gunde", "Double Strike", 4, 2.37, 1.0)]
    [InlineData("Mara", "Skittering Blades", 4, 2.37, 1.04)]
    [InlineData("Tariq", "Heavy Strike", 4, 2.37, 1.0)]
    public void A_Diamond_Strike_Beam_Deals_A_Share_Of_Main_Stat(string hero, string ability, int rank, double coefficient,
        double balancing)
    {
        var fight = StepFights.Of(hero, augmentations: [new(DiamondStrike.AspectId, rank)]).WithoutDamageSpread();
        fight.ForceProcs(key => key == DiamondStrike.ProcKey ? true : null);

        fight.Cast(ability);
        fight.Wait(1);

        AssertRatio(coefficient * balancing, fight.Damage(Beam)[0].Value / fight.MainStat());
    }

    [Fact]
    public void Each_Diamond_Strike_Beam_Amplifies_The_Next_By_40_Percent_Up_To_5_Stacks()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(DiamondStrike.AspectId, 1)]).WithoutDamageSpread();
        fight.ForceProcs(key => key == DiamondStrike.ProcKey ? true : null);

        for (var cast = 0; cast < 8; cast++) fight.Cast("Frost Bolt");
        fight.Wait(1);

        var beams = fight.Damage(Beam);

        using var check = new Checks(fight);
        check.True(beams.Count >= 8, "at least one beam per bolt");
        check.Equal(fight.DamageBetween(except: Beam).Count, beams.Count, what: "one beam per hit, the bolts' and the others'");
        for (var i = 1; i < beams.Count; i++) check.Ratio(1 + 0.4 * Math.Min(i, 5), beams[i].Value / beams[0].Value, what: $"beam {i + 1}");
    }

    [Fact]
    public void Diamond_Strikes_Amplification_Lasts_20_Seconds()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(DiamondStrike.AspectId, 1)]);
        var rolls = 0;
        fight.ForceProcs(key => key == DiamondStrike.ProcKey ? rolls++ == 0 : null);

        fight.Cast("Frost Bolt");
        var start = fight.Damage(Beam).Single().Time.TotalSeconds;

        fight.WaitUntil(start + 20 - 0.1);
        Assert.True(fight.Has(DiamondStrike.Amplified, on: fight.Enemy));
        fight.WaitUntil(start + 20 + 0.1);
        Assert.False(fight.Has(DiamondStrike.Amplified, on: fight.Enemy));
    }

    [Fact]
    public void Diamond_Strikes_Amplification_Is_On_One_Enemy()
    {
        var fight = StepFights.Of("Rime", enemies: 2, augmentations: [new(DiamondStrike.AspectId, 1)]).WithoutDamageSpread();
        fight.ForceProcs(key => key == DiamondStrike.ProcKey ? true : null);

        for (var cast = 0; cast < 3; cast++) fight.Cast("Frost Bolt", target: fight.Enemies()[0]);
        fight.Cast("Frost Bolt", target: fight.Enemies()[1]);
        fight.Wait(1);

        var firstBeamOnEachEnemy = fight.FirstHitOnEachEnemy(Beam);

        AssertRatio(1.0, firstBeamOnEachEnemy[1] / firstBeamOnEachEnemy[0]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Each_Harmonious_Soul_Stack_Adds_35_Percent_To_Diamond_Strike(int stacks)
    {
        double FirstBeam(int stacks)
        {
            var fight = StepFights.Of("Rime", enemies: 1 + stacks, augmentations: [new(DiamondStrike.AspectId, 1)],
                gemPower: new() { [GemColor.Diamond] = 100 }).WithoutDamageSpread();
            fight.ForceProcs(key => key == DiamondStrike.ProcKey ? true : null);

            foreach (var enemy in fight.Enemies().Skip(1).ToList()) fight.Defeat(enemy);
            fight.Cast("Frost Bolt");

            return fight.Damage(Beam)[0].Value;
        }

        AssertRatio((1 + 0.35 * stacks) * (1 + 0.006 * stacks), FirstBeam(stacks) / FirstBeam(stacks: 0));
    }

    [Fact]
    public void Diamond_Strikes_Amplification_Multiplies_With_Its_Harmonious_Soul_Bonus()
    {
        var fight = StepFights.Of("Rime", enemies: 3, augmentations: [new(DiamondStrike.AspectId, 1)],
            gemPower: new() { [GemColor.Diamond] = 100 }).WithoutDamageSpread();
        fight.ForceProcs(key => key == DiamondStrike.ProcKey ? true : null);

        foreach (var enemy in fight.Enemies().Skip(1).ToList()) fight.Defeat(enemy);
        fight.Cast("Frost Bolt");
        fight.Cast("Frost Bolt");
        fight.Wait(1);

        var beams = fight.Damage(Beam);

        AssertRatio(1.4, beams[1].Value / beams[0].Value);
    }
}
