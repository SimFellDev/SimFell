using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class WeaponVoidbringersTouch
{
    [Theory]
    [InlineData("Rime", "Frost Bolt")]
    [InlineData("Ardeos", "Infernal Wave")]
    [InlineData("Elarion", "Focused Shot")]
    [InlineData("Gunde", "Double Strike")]
    [InlineData("Mara", "Widow's Bite")]
    [InlineData("Tariq", "Skull Crusher")]
    public void Voidbringers_Touch_Erupts_After_15_Seconds(string hero, string ability)
    {
        var f = StepFights.Of(hero, weaponAbilityId: VoidbringersTouch.AbilityId);
        f.FillResources();

        f.Cast<VoidbringersTouch>();
        double start = f.CompletedAt("Voidbringer's Touch");
        f.Cast(ability);

        f.WaitUntil(start + 15 - 0.1);
        Assert.Empty(f.Damage<VoidbringersTouch>());
        f.WaitUntil(start + 15 + 0.1);
        Assert.Single(f.Damage<VoidbringersTouch>());
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1.04)]
    [InlineData("Ardeos", "Infernal Wave", 1.1)]
    [InlineData("Elarion", "Focused Shot", 1.08)]
    [InlineData("Gunde", "Double Strike", 1.0)]
    [InlineData("Mara", "Widow's Bite", 1.04)]
    [InlineData("Tariq", "Skull Crusher", 1.0)]
    public void Voidbringers_Touch_Erupts_For_10_Percent_Of_Your_Damage_As_A_Critical_Strike(string hero, string ability, double balancing)
    {
        var f = StepFights.Of(hero, weaponAbilityId: VoidbringersTouch.AbilityId).WithoutDamageSpread();
        f.FillResources();

        f.Cast<VoidbringersTouch>();
        f.Cast(ability);
        f.Wait(20);

        var eruption = f.Damage<VoidbringersTouch>().Single();
        double stored = 0.10 * f.DamageBetween(before: eruption.Time).Sum(hit => hit.Value);

        using var check = new Checks(f);
        check.Equal(1.0, eruption.CritChance);
        check.Ratio(stored * 2 * balancing, eruption.Value, what: "the eruption, over the 10% stored");
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1.04)]
    [InlineData("Ardeos", "Infernal Wave", 1.1)]
    [InlineData("Elarion", "Focused Shot", 1.08)]
    [InlineData("Gunde", "Double Strike", 1.0)]
    [InlineData("Mara", "Widow's Bite", 1.04)]
    [InlineData("Tariq", "Skull Crusher", 1.0)]
    public void Voidbringers_Touch_Stores_Damage_Dealt_To_Other_Enemies(string hero, string ability, double balancing)
    {
        var f = StepFights.Of(hero, enemies: 2, weaponAbilityId: VoidbringersTouch.AbilityId).WithoutDamageSpread();
        f.FillResources();

        f.Cast<VoidbringersTouch>(target: f.Enemies()[0]);
        f.Cast(ability, target: f.Enemies()[1]);
        f.Wait(20);

        var eruption = f.Damage<VoidbringersTouch>().Single();
        double stored = 0.10 * f.DamageBetween(before: eruption.Time).Sum(hit => hit.Value);

        using var check = new Checks(f);
        check.True(f.Damage(ability).All(hit => hit.Target == f.Enemies()[1].Name));
        check.True(eruption.Target == f.Enemies()[0].Name);
        check.Ratio(stored * 2 * balancing, eruption.Value, what: "the eruption, over the 10% stored");
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt")]
    [InlineData("Ardeos", "Infernal Wave")]
    [InlineData("Elarion", "Focused Shot")]
    [InlineData("Gunde", "Double Strike")]
    [InlineData("Mara", "Widow's Bite")]
    [InlineData("Tariq", "Skull Crusher")]
    public void Voidbringers_Touch_Erupts_As_Soon_As_It_Holds_4250_Percent_Main_Stat(string hero, string ability)
    {
        var f = StepFights.Of(hero, expertise: 100, weaponAbilityId: VoidbringersTouch.AbilityId);

        f.Cast<VoidbringersTouch>();
        double start = f.CompletedAt("Voidbringer's Touch");
        for (int cast = 0; cast < 50 && f.Damage<VoidbringersTouch>().Count == 0; cast++)
        {
            f.FillResources();
            f.Cast(ability);
        }

        Assert.True(f.Damage<VoidbringersTouch>().Single().Time.TotalSeconds < start + 15 - 0.1);
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1.04)]
    [InlineData("Ardeos", "Infernal Wave", 1.1)]
    [InlineData("Elarion", "Focused Shot", 1.08)]
    [InlineData("Gunde", "Double Strike", 1.0)]
    [InlineData("Mara", "Widow's Bite", 1.04)]
    [InlineData("Tariq", "Skull Crusher", 1.0)]
    public void An_Eruption_At_The_Cap_Deals_4250_Percent_Main_Stat_Raised_By_Expertise(string hero, string ability, double balancing)
    {
        var f = StepFights.Of(hero, expertise: 100, weaponAbilityId: VoidbringersTouch.AbilityId).WithoutDamageSpread();

        f.Cast<VoidbringersTouch>();
        for (int cast = 0; cast < 50 && f.Damage<VoidbringersTouch>().Count == 0; cast++)
        {
            f.FillResources();
            f.Cast(ability);
        }

        double eruption = f.Damage<VoidbringersTouch>().Single().Value;

        AssertRatio(42.5 * 2 * (1 + 100) * balancing, eruption / f.MainStat());
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt")]
    [InlineData("Ardeos", "Infernal Wave")]
    [InlineData("Elarion", "Focused Shot")]
    [InlineData("Gunde", "Double Strike")]
    [InlineData("Mara", "Widow's Bite")]
    [InlineData("Tariq", "Skull Crusher")]
    public void Voidbringers_Touch_Erupts_At_Once_When_It_Holds_More_Than_Its_Enemys_Health(string hero, string ability)
    {
        var f = StepFights.Of(hero, enemies: 2, weaponAbilityId: VoidbringersTouch.AbilityId);
        f.FillResources();

        f.Cast<VoidbringersTouch>(target: f.Enemies()[0]);
        f.SetHealth(1e-8, on: f.Enemies()[0]);
        f.Cast(ability, target: f.Enemies()[1]);
        f.Wait(1);

        var eruption = f.Damage<VoidbringersTouch>().Single();

        using var check = new Checks(f);
        check.True(eruption.Target == f.Enemies()[0].Name);
        check.Seconds(f.Damage(ability)[0].Time.TotalSeconds, eruption.Time.TotalSeconds);
    }
}
