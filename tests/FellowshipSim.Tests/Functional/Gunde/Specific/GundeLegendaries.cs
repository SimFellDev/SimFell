using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;

namespace FellowshipSim.Tests.Functional;

public class GundeLegendaries
{
    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 5)]
    public void Bloody_Mess_Makes_Grim_Carve_Spin_2_More_Times(bool legendary, int spins)
    {
        var f = StepFights.Gunde(legendaries: legendary ? [BloodyMess.HeadItemId] : null);

        f.Cast<GrimCarve>();
        f.Wait(3.0);

        Assert.Equal(spins, f.Damage<GrimCarve>().Count);
    }

    [Fact]
    public void Bloody_Mess_Spins_All_Count_For_Carnage()
    {
        var spinsAlone = StepFights.Gunde(legendaries: [BloodyMess.HeadItemId]).WithoutDamageSpread();
        spinsAlone.Cast<GrimCarve>();
        spinsAlone.Wait(3.0);

        var f = StepFights.Gunde(talents: [Carnage.TalentId], legendaries: [BloodyMess.HeadItemId]).WithoutDamageSpread();
        f.Cast<Rupture>();
        double ruptureEnd = f.CompletedAt("Rupture") + (60 - 5) / f.AccelerationRate<Rupture>();
        f.Cast<HeartSplitter>();
        double heartSplitterEnd = f.CompletedAt("Heart Splitter") + (12 - 5) / f.AccelerationRate<HeartSplitter>();
        f.Cast<GrimCarve>();
        f.Wait(3.0);
        var spins = f.Damage<GrimCarve>();

        using var check = new Checks(f);
        check.Equal(5, spins.Count);
        for (int i = 0; i < Math.Min(5, spins.Count); i++)
            check.Ratio(1.25, spins[i].Value / spinsAlone.Damage<GrimCarve>()[i].Value, what: $"spin {i + 1} over the same spin without Carnage");
        f.WaitUntil(heartSplitterEnd - 0.1);
        check.False(f.IsReady<HeartSplitter>());
        f.WaitUntil(heartSplitterEnd + 0.1);
        check.True(f.IsReady<HeartSplitter>());
        f.WaitUntil(ruptureEnd - 0.1);
        check.False(f.IsReady<Rupture>());
        f.WaitUntil(ruptureEnd + 0.1);
        check.True(f.IsReady<Rupture>());
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Bleeding_Hearts_Gives_Heart_Splitter_2_Charges(bool legendary, int charges)
    {
        var f = StepFights.Gunde(legendaries: legendary ? [BleedingHearts.ChestItemId] : null);
        Assert.Equal(charges, f.Charges<HeartSplitter>());

        for (int cast = 0; cast < charges; cast++) f.Cast<HeartSplitter>();

        using var check = new Checks(f);
        check.Equal(0, f.Charges<HeartSplitter>());
        check.False(f.IsReady<HeartSplitter>());
    }

    [Fact]
    public void Bleeding_Hearts_Has_A_25_Percent_Chance_Of_An_Extra_Strike()
    {
        var f = StepFights.Gunde(legendaries: [BleedingHearts.ChestItemId]);
        var procs = f.ForceProcs(key => key == BleedingHearts.ProcKey ? false : null);

        f.Cast<HeartSplitter>();

        Assert.Equal([0.25], procs.ChancesOf(BleedingHearts.ProcKey));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Bleeding_Hearts_Extra_Strike_Hits_Again_With_Its_Own_Exsanguinate(bool proc, int strikes)
    {
        var f = StepFights.Gunde(legendaries: [BleedingHearts.ChestItemId]);
        f.ForceProcs(key => key == BleedingHearts.ProcKey ? proc : null);

        f.Cast<HeartSplitter>();

        using var check = new Checks(f);
        check.Equal(strikes, f.Damage<HeartSplitter>().Count);
        check.Equal(strikes, f.Damage("Exsanguinate").Count);
        check.Equal(1, f.CastsCompleted("Heart Splitter").Count);
        check.Equal(1, f.Charges<HeartSplitter>());
    }

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(0.81, 1.0)]
    [InlineData(0.8, 0.0)]
    [InlineData(0.5, 0.0)]
    public void Bleeding_Hearts_Gives_Heart_Splitter_100_Percent_Crit_Above_80_Percent_Health(double health, double critChance)
    {
        var f = StepFights.Gunde(legendaries: [BleedingHearts.ChestItemId]);
        f.ForceProcs(key => key == BleedingHearts.ProcKey ? false : null);
        f.SetHealth(health);

        f.Cast<HeartSplitter>();

        Assert.Equal(critChance, f.Damage<HeartSplitter>().Single().CritChance, 1e-9);
    }

    [Fact]
    public void Owed_In_Blood_Gives_Carrion_Onslaught_For_12_Seconds()
    {
        var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]);
        f.Apply(OwedInBlood.Buff, stacks: 10);

        f.Cast<OwedInBlood>();
        double end = f.CompletedAt("Owed in Blood") + 12.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(CarrionOnslaught.Buff));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(CarrionOnslaught.Buff));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(84)]
    public void Carrion_Onslaught_Raises_The_Next_Blood_Arc_By_1_2_Plus_0_02_Per_Stack_Consumed(int stacks)
    {
        double BloodArcHit(int stacks)
        {
            var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]).WithoutDamageSpread();
            if (stacks > 0) f.Apply(OwedInBlood.Buff, stacks: stacks);

            if (stacks > 0) f.Cast<OwedInBlood>();
            f.Cast<BloodArc>();

            return f.Damage<BloodArc>().Single().Value;
        }

        AssertRatio(1.2 + 0.02 * stacks, BloodArcHit(stacks) / BloodArcHit(0));
    }

    [Fact]
    public void Carrion_Onslaught_Is_Used_Up_By_The_Next_Blood_Arc()
    {
        var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]).WithoutDamageSpread();
        f.Apply(OwedInBlood.Buff, stacks: 10);

        f.Cast<OwedInBlood>();
        f.Cast<BloodArc>();
        bool buffAfterFirstArc = f.Has(CarrionOnslaught.Buff);
        f.CastWhenReady("Blood Arc");

        var arcs = f.Damage<BloodArc>();

        using var check = new Checks(f);
        check.False(buffAfterFirstArc);
        check.Ratio(1.0 / (1.2 + 0.02 * 10), arcs[1].Value / arcs[0].Value);
    }

    [Theory]
    [InlineData(84, 28)]
    [InlineData(80, 27)]
    [InlineData(51, 17)]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    public void Carrion_Onslaught_Blood_Arc_Drops_A_Feather_Per_Third_Stack_Consumed(int stacks, int feathers)
    {
        var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]);
        f.ForceProcs(key => key == FellowshipSim.Core.Heroes.Gunde.Gunde.FeatherProcKey ? false : null);
        f.Apply(OwedInBlood.Buff, stacks: stacks);

        f.Cast<OwedInBlood>();
        f.Cast<BloodArc>();
        f.Wait(12.0);

        using var check = new Checks(f);
        check.False(f.Has(CarrionOnslaught.Feathers));
        check.Equal(feathers, f.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(false, 150)]
    [InlineData(true, 250)]
    public void Carrion_Onslaught_Raises_The_Maximum_Stacks_Of_Owed_In_Blood_From_150_To_250(bool legendary, int max)
    {
        var f = StepFights.Gunde(legendaries: legendary ? [CarrionOnslaught.LegsItemId] : null);

        ((FellowshipSim.Core.Heroes.Gunde.Gunde)f.Hero).CollectFeathers(f.Context, 300);
        f.Wait(1);
        Assert.Equal(max, f.Stacks(OwedInBlood.Buff));
        f.Cast<OwedInBlood>();

        Assert.Equal(max * f.Hero.PrimaryAttribute(f.Now), ((FellowshipSim.Core.Heroes.Gunde.Gunde)f.Hero).Rend.RawTotal(f.Enemy), 3);
    }

    [Fact]
    public void Carrion_Onslaught_Has_250_Stacks_Drop_83_Feathers_Over_16_Seconds()
    {
        var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]);
        f.ForceProcs(key => key == FellowshipSim.Core.Heroes.Gunde.Gunde.FeatherProcKey ? false : null);
        ((FellowshipSim.Core.Heroes.Gunde.Gunde)f.Hero).CollectFeathers(f.Context, 300);
        f.Wait(1);

        f.Cast<OwedInBlood>();
        f.Cast<BloodArc>();
        double arc = f.CompletedAt("Blood Arc");

        using var check = new Checks(f);
        f.WaitUntil(arc + 16.0 - 0.1);
        check.Equal(3, f.Stacks(CarrionOnslaught.Feathers));
        f.WaitUntil(arc + 16.0 + 0.1);
        check.False(f.Has(CarrionOnslaught.Feathers));
        f.Wait(1);
        check.Equal(83, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Carrion_Onslaughts_Next_Blood_Arc_Replaces_The_Feathers_Left()
    {
        var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]);
        f.ForceProcs(key => key == FellowshipSim.Core.Heroes.Gunde.Gunde.FeatherProcKey ? false : null);
        ((FellowshipSim.Core.Heroes.Gunde.Gunde)f.Hero).CollectFeathers(f.Context, 300);
        f.Wait(1);
        f.Cast<OwedInBlood>();
        f.Cast<BloodArc>();
        double firstArc = f.CompletedAt("Blood Arc");
        f.WaitUntil(firstArc + 8.5);
        f.Cast<OwedInBlood>();
        int consumed = 50;
        f.CastWhenReady("Blood Arc");
        double secondArc = f.CompletedAt("Blood Arc");

        using var check = new Checks(f);
        check.Equal((int)Math.Round(consumed / 3.0) - 10, f.Stacks(CarrionOnslaught.Feathers));
        f.WaitUntil(secondArc + 2.0 - 0.1);
        check.Equal((int)Math.Round(consumed / 3.0) - 10, f.Stacks(CarrionOnslaught.Feathers));
        f.WaitUntil(secondArc + 2.0 + 0.1);
        check.False(f.Has(CarrionOnslaught.Feathers));
    }

    [Fact]
    public void Carrion_Onslaught_Spends_A_Drop_While_20_Feathers_Are_Alive()
    {
        var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]);
        f.ForceProcs(key => key == FellowshipSim.Core.Heroes.Gunde.Gunde.FeatherProcKey ? false : null);
        f.Apply(OwedInBlood.Buff, stacks: 84);

        f.Cast<OwedInBlood>();
        ((FellowshipSim.Core.Heroes.Gunde.Gunde)f.Hero).CollectFeathers(f.Context, 20);
        f.Cast<BloodArc>();
        bool waitingAfterFirstDrop = f.Stacks(CarrionOnslaught.Feathers) == 18;
        f.Wait(6.0);

        using var check = new Checks(f);
        check.True(waitingAfterFirstDrop);
        check.Equal(20 + 18, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Carrion_Onslaught_Is_Legendary_Power_793()
    {
        var legendary = new CarrionOnslaught();

        Assert.Equal(793, legendary.LegendaryPowerId);
        Assert.Equal([5900], legendary.ItemIds);
    }

    [Fact]
    public void Carrion_Onslaught_Drops_10_Feathers_At_Once_Then_10_Every_2_Seconds()
    {
        var f = StepFights.Gunde(legendaries: [CarrionOnslaught.LegsItemId]);
        f.ForceProcs(key => key == FellowshipSim.Core.Heroes.Gunde.Gunde.FeatherProcKey ? false : null);
        f.Apply(OwedInBlood.Buff, stacks: 84);

        f.Cast<OwedInBlood>();
        f.Cast<BloodArc>();
        double arc = f.CompletedAt("Blood Arc");

        using var check = new Checks(f);
        check.Equal(18, f.Stacks(CarrionOnslaught.Feathers));
        f.WaitUntil(arc + 2.0 - 0.1);
        check.Equal(18, f.Stacks(CarrionOnslaught.Feathers));
        f.WaitUntil(arc + 2.0 + 0.1);
        check.Equal(8, f.Stacks(CarrionOnslaught.Feathers));
        f.WaitUntil(arc + 4.0 - 0.1);
        check.Equal(8, f.Stacks(CarrionOnslaught.Feathers));
        f.WaitUntil(arc + 4.0 + 0.1);
        check.False(f.Has(CarrionOnslaught.Feathers));
    }
}
