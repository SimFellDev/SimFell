using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Tests.Functional;

public class ElarionAbilities
{
    [Theory]
    [InlineData("Focused Shot")]
    [InlineData("Celestial Shot")]
    public void Single_Target_Abilities_Hit_Only_The_Chosen_Enemy(string ability)
    {
        var fight = StepFights.Elarion(enemies: 3);
        var second = fight.Enemies()[1];

        fight.Cast(ability, target: second);
        fight.Wait(1.0);

        Assert.Equal([second.Name], fight.Damage(ability).Select(hit => hit.Target));
    }

    [Fact]
    public void Multishot_Hits_Every_Enemy_For_The_Same_Damage()
    {
        var fight = StepFights.Elarion(enemies: 3).WithoutDamageSpread();

        fight.Cast<Multishot>();

        var hits = fight.Damage<Multishot>();

        using var check = new Checks(fight);
        check.Equal(3, hits.Select(hit => hit.Target).Distinct().Count());
        check.Equal(3, hits.Count);
        foreach (var hit in hits) check.Ratio(1.0, hit.Value / hits[0].Value, what: $"arrow on {hit.Target}");
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    public void An_Empowered_Multishot_Fires_At_Least_3_Arrows(int enemies, int arrows)
    {
        var fight = StepFights.Elarion(enemies: enemies);

        fight.Cast<SkystridersSupremacy>();
        fight.Cast<Multishot>();

        Assert.Equal(arrows, fight.Damage<Multishot>().Count);
    }

    [Fact]
    public void Celestial_Impetus_Holds_At_Most_2_Charges()
    {
        var fight = StepFights.Elarion();
        fight.ForceProcs(key => key == CelestialShot.ImpetusProcKey ? true : null);

        fight.Cast<FocusedShot>();
        fight.Cast<FocusedShot>();
        fight.Cast<FocusedShot>();
        fight.Wait(1.0);

        Assert.Equal(2, fight.Stacks(CelestialShot.Impetus));
    }

    [Fact]
    public void A_Celestial_Shot_Using_Celestial_Impetus_Marks_Its_Target_With_3_Stacks()
    {
        var fight = StepFights.Elarion();
        fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? false : null);
        fight.Apply(CelestialShot.Impetus);

        fight.Cast<CelestialShot>();

        Assert.Equal(3, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(8, 3)]
    public void Highwind_Arrow_Hits_Its_Target_And_Ricochets_To_Up_To_2_More(int enemies, int hits)
    {
        var fight = StepFights.Elarion(enemies: enemies);

        fight.Cast<HighwindArrow>();
        fight.Wait(1.0);

        using var check = new Checks(fight);
        check.Equal(hits, fight.Damage<HighwindArrow>().Count);
        check.Equal(hits, fight.Damage<HighwindArrow>().Select(hit => hit.Target).Distinct().Count());
        check.Equal(1, fight.Damage<HighwindArrow>().Count(hit => hit.Target == fight.Enemy.Name));
    }

    [Fact]
    public void Highwind_Arrow_Ricochets_Deal_50_Percent_Of_The_First_Hit()
    {
        var fight = StepFights.Elarion(enemies: 3).WithoutDamageSpread();

        fight.Cast<HighwindArrow>();
        fight.Wait(1.0);

        var hits = fight.Damage<HighwindArrow>();

        using var check = new Checks(fight);
        check.Ratio(0.5, hits[1].Value / hits[0].Value);
        check.Ratio(0.5, hits[2].Value / hits[0].Value);
    }

    [Fact]
    public void Every_Heartseeker_Barrage_Arrow_Deals_The_Same_Damage()
    {
        var fight = StepFights.Elarion().WithoutDamageSpread();

        fight.Cast<HeartseekerBarrage>();
        fight.Wait(1.0);

        var arrows = fight.Damage<HeartseekerBarrage>();

        using var check = new Checks(fight);
        check.True(arrows.Count > 1);
        for (var i = 1; i < arrows.Count; i++) check.Ratio(1.0, arrows[i].Value / arrows[0].Value, what: $"arrow {i + 1}");
    }

    [Fact]
    public void A_Heartseeker_Barrage_Salvo_Can_Erupt_On_The_Enemies_Near_Its_Target()
    {
        var fight = StepFights.Elarion(enemies: 12);
        fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true
            : key == LunarlightSalvo.EruptProcKey ? true
            : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);

        fight.Cast<HeartseekerBarrage>();
        fight.Wait(1.0);

        var eruption = fight.Damage("Lunarlight Salvo: Erupt");

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage("Lunarlight Salvo").Count);
        check.Equal(11, eruption.Count);
        check.Equal(11, eruption.Select(hit => hit.Target).Distinct().Count());
        check.False(eruption.Any(hit => hit.Target == fight.Enemy.Name));
    }

    [Fact]
    public void Every_Starfall_Volley_Strike_Hits_Every_Enemy()
    {
        var fight = StepFights.Elarion(enemies: 5);

        fight.Cast<StarfallVolley>();
        fight.Wait(10.0);

        var hitsPerEnemy = fight.Damage<StarfallVolley>().GroupBy(hit => hit.Target).Select(g => g.Count()).ToList();

        using var check = new Checks(fight);
        check.Equal(5, hitsPerEnemy.Count, what: "enemies hit");
        check.True(hitsPerEnemy[0] > 1);
        check.Equal(1, hitsPerEnemy.Distinct().Count(), what: "different hit counts");
    }

    [Fact]
    public void Two_Starfall_Volleys_Fall_At_Once_And_Each_Ends_8_Seconds_After_Its_Cast()
    {
        var aloneScenario = StepFights.Elarion();

        aloneScenario.Cast<StarfallVolley>();
        aloneScenario.Wait(12.0);
        var aloneHits = aloneScenario.Damage<StarfallVolley>().Count;

        var overlapScenario = StepFights.Elarion();

        overlapScenario.Cast<StarfallVolley>();
        var firstEnd = overlapScenario.CompletedAt("Starfall Volley") + 8.0;
        overlapScenario.ResetCooldown<StarfallVolley>();
        overlapScenario.Cast<StarfallVolley>();
        var secondEnd = overlapScenario.CompletedAt("Starfall Volley") + 8.0;
        overlapScenario.Wait(12.0);
        var hits = overlapScenario.Damage<StarfallVolley>();

        using var check = new Checks(overlapScenario);
        check.Equal(2 * aloneHits, hits.Count);
        check.True(hits.Any(hit => hit.Time.TotalSeconds > firstEnd && hit.Time.TotalSeconds <= secondEnd), "the second volley strikes after the first ends");
        check.False(hits.Any(hit => hit.Time.TotalSeconds > secondEnd), "a hit after the second volley ends");
    }

    [Fact]
    public void Skystriders_Grace_Gives_30_Percent_Haste_For_20_Seconds()
    {
        var fight = StepFights.Elarion();

        fight.Cast<SkystridersGrace>();
        var start = fight.CompletedAt("Skystrider's Grace");

        using var check = new Checks(fight);
        check.Equal(0.3, fight.Haste());
        fight.WaitUntil(start + 19.9);
        check.Equal(0.3, fight.Haste());
        fight.WaitUntil(start + 20.1);
        check.Equal(0.0, fight.Haste());
    }

    [Fact]
    public void Lunarlight_Mark_Marks_Up_To_12_Enemies_With_3_Stacks()
    {
        var fight = StepFights.Elarion(enemies: 20);

        fight.Cast<LunarlightMark>();

        var stacks = fight.Enemies().Select(enemy => fight.Stacks(LunarlightMark.Debuff, on: enemy)).ToList();

        using var check = new Checks(fight);
        check.Equal(3, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
        check.Equal(12, stacks.Count(s => s == 3));
        check.Equal(8, stacks.Count(s => s == 0));
    }

    [Fact]
    public void A_Spirit_Refund_Marks_The_Target_With_5_Stacks_And_2_Other_Enemies_With_2()
    {
        var fight = StepFights.Elarion(enemies: 4);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true
            : key == LunarlightSalvo.ProcKey ? false
            : null);

        fight.Cast<CelestialShot>();
        fight.Wait(0.5);

        var others = fight.Enemies().Where(enemy => enemy != fight.Enemy).Select(enemy => fight.Stacks(LunarlightMark.Debuff, on: enemy)).ToList();

        using var check = new Checks(fight);
        check.Equal(5, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
        check.Equal(2, others.Count(s => s == 2));
        check.Equal(1, others.Count(s => s == 0));
    }

    [Fact]
    public void Event_Horizon_Gives_20_Percent_More_Damage_For_20_Seconds()
    {
        var plainScenario = StepFights.Elarion().WithoutDamageSpread();

        plainScenario.Cast<FocusedShot>();
        var plainShotDamage = plainScenario.Damage<FocusedShot>().Single().Value;

        var horizonScenario = StepFights.Elarion().WithoutDamageSpread();
        horizonScenario.Set(Hero.SpiritPoints, 100);

        horizonScenario.Cast<EventHorizon>();
        var start = horizonScenario.CompletedAt("Event Horizon");

        using var check = new Checks(horizonScenario);
        check.True(horizonScenario.Has(EventHorizon.Buff));

        horizonScenario.Cast<FocusedShot>();
        var horizonShotDamage = horizonScenario.Damage<FocusedShot>().Single().Value;
        check.Ratio(1.2, horizonShotDamage / plainShotDamage);

        horizonScenario.WaitUntil(start + 19.9);
        check.True(horizonScenario.Has(EventHorizon.Buff));
        horizonScenario.WaitUntil(start + 20.1);
        check.False(horizonScenario.Has(EventHorizon.Buff));
    }

    [Fact]
    public void Event_Horizon_Cannot_Interrupt_Another_Cast()
    {
        var fight = StepFights.Elarion();

        fight.Set(Hero.SpiritPoints, 100);

        fight.StartCast<FocusedShot>();
        fight.Wait(0.5);

        var attempt = fight.TryCast<EventHorizon>();
        fight.Wait(2.0);

        using var check = new Checks(fight);
        check.False(attempt.Succeeded);
        check.True(attempt.Reason?.Contains("already casting") == true, "refused as already casting");
        check.Equal(1, fight.Damage<FocusedShot>().Count);
        check.False(fight.Has(EventHorizon.Buff));
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(48)]
    public void Multishot_Loses_Damage_Past_12_Enemies(int enemies)
    {
        StepDriver Fight(int enemyCount)
        {
            var fight = StepFights.Elarion(enemies: enemyCount).WithoutDamageSpread();

            fight.Cast<Multishot>();
            return fight;
        }

        var alone = Fight(1).FirstHitOnEachEnemy("Multishot").Single();
        var crowd = Fight(enemies).FirstHitOnEachEnemy("Multishot");

        var expected = enemies <= 12 ? 1.0 : Math.Sqrt(12.0 / enemies);

        using var check = new Checks();
        check.Equal(enemies, crowd.Count, what: "enemies hit");
        for (var i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(48)]
    public void Starfall_Volley_Loses_Damage_Past_12_Enemies(int enemies)
    {
        StepDriver Fight(int enemyCount)
        {
            var fight = StepFights.Elarion(enemies: enemyCount).WithoutDamageSpread();

            fight.Cast<StarfallVolley>();
            fight.Wait(1.0);
            return fight;
        }

        var alone = Fight(1).FirstHitOnEachEnemy("Starfall Volley").Single();
        var crowd = Fight(enemies).FirstHitOnEachEnemy("Starfall Volley");

        var expected = enemies <= 12 ? 1.0 : Math.Sqrt(12.0 / enemies);

        using var check = new Checks();
        check.Equal(enemies, crowd.Count, what: "enemies hit");
        for (var i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }
}
