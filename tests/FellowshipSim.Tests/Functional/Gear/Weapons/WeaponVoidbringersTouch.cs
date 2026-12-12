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
        var fight = StepFights.Of(hero, weaponAbilityId: VoidbringersTouch.AbilityId);
        fight.FillResources();

        fight.Cast<VoidbringersTouch>();
        var start = fight.CompletedAt("Voidbringer's Touch");
        fight.Cast(ability);

        fight.WaitUntil(start + 15 - 0.1);
        Assert.Empty(fight.Damage<VoidbringersTouch>());
        fight.WaitUntil(start + 15 + 0.1);
        Assert.Single(fight.Damage<VoidbringersTouch>());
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
        var fight = StepFights.Of(hero, weaponAbilityId: VoidbringersTouch.AbilityId).WithoutDamageSpread();
        fight.FillResources();

        fight.Cast<VoidbringersTouch>();
        fight.Cast(ability);
        fight.Wait(20);

        var eruption = fight.Damage<VoidbringersTouch>().Single();
        var stored = 0.10 * fight.DamageBetween(before: eruption.Time).Sum(hit => hit.Value);

        using var check = new Checks(fight);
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
        var fight = StepFights.Of(hero, enemies: 2, weaponAbilityId: VoidbringersTouch.AbilityId).WithoutDamageSpread();
        fight.FillResources();

        fight.Cast<VoidbringersTouch>(target: fight.Enemies()[0]);
        fight.Cast(ability, target: fight.Enemies()[1]);
        fight.Wait(20);

        var eruption = fight.Damage<VoidbringersTouch>().Single();
        var stored = 0.10 * fight.DamageBetween(before: eruption.Time).Sum(hit => hit.Value);

        using var check = new Checks(fight);
        check.True(fight.Damage(ability).All(hit => hit.Target == fight.Enemies()[1].Name));
        check.True(eruption.Target == fight.Enemies()[0].Name);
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
        var fight = StepFights.Of(hero, expertise: 100, weaponAbilityId: VoidbringersTouch.AbilityId);

        fight.Cast<VoidbringersTouch>();
        var start = fight.CompletedAt("Voidbringer's Touch");
        for (var cast = 0; cast < 50 && fight.Damage<VoidbringersTouch>().Count == 0; cast++)
        {
            fight.FillResources();
            fight.Cast(ability);
        }

        Assert.True(fight.Damage<VoidbringersTouch>().Single().Time.TotalSeconds < start + 15 - 0.1);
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
        var fight = StepFights.Of(hero, expertise: 100, weaponAbilityId: VoidbringersTouch.AbilityId).WithoutDamageSpread();

        fight.Cast<VoidbringersTouch>();
        for (var cast = 0; cast < 50 && fight.Damage<VoidbringersTouch>().Count == 0; cast++)
        {
            fight.FillResources();
            fight.Cast(ability);
        }

        var eruption = fight.Damage<VoidbringersTouch>().Single().Value;

        AssertRatio(42.5 * 2 * (1 + 100) * balancing, eruption / fight.MainStat());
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
        var fight = StepFights.Of(hero, enemies: 2, weaponAbilityId: VoidbringersTouch.AbilityId);
        fight.FillResources();

        fight.Cast<VoidbringersTouch>(target: fight.Enemies()[0]);
        fight.SetHealth(1e-8, on: fight.Enemies()[0]);
        fight.Cast(ability, target: fight.Enemies()[1]);
        fight.Wait(1);

        var eruption = fight.Damage<VoidbringersTouch>().Single();

        using var check = new Checks(fight);
        check.True(eruption.Target == fight.Enemies()[0].Name);
        check.Seconds(fight.Damage(ability)[0].Time.TotalSeconds, eruption.Time.TotalSeconds);
    }
}
