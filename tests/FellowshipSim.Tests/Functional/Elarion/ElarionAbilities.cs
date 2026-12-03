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
        var f = StepFights.Elarion(enemies: 3);
        var second = f.Enemies()[1];

        f.Cast(ability, target: second);
        f.Wait(1.0);

        Assert.Equal([second.Name], f.Damage(ability).Select(hit => hit.Target));
    }

    [Fact]
    public void Multishot_Hits_Every_Enemy_For_The_Same_Damage()
    {
        var f = StepFights.Elarion(enemies: 3).WithoutDamageSpread();

        f.Cast<Multishot>();

        var hits = f.Damage<Multishot>();

        using var check = new Checks(f);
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
        var f = StepFights.Elarion(enemies: enemies);

        f.Cast<SkystridersSupremacy>();
        f.Cast<Multishot>();

        Assert.Equal(arrows, f.Damage<Multishot>().Count);
    }

    [Fact]
    public void Celestial_Impetus_Holds_At_Most_2_Charges()
    {
        var f = StepFights.Elarion();
        f.ForceProcs(key => key == CelestialShot.ImpetusProcKey ? true : null);

        f.Cast<FocusedShot>();
        f.Cast<FocusedShot>();
        f.Cast<FocusedShot>();
        f.Wait(1.0);

        Assert.Equal(2, f.Stacks(CelestialShot.Impetus));
    }

    [Fact]
    public void A_Celestial_Shot_Using_Celestial_Impetus_Marks_Its_Target_With_3_Stacks()
    {
        var f = StepFights.Elarion();
        f.ForceProcs(key => key == LunarlightSalvo.ProcKey ? false : null);
        f.Apply(CelestialShot.Impetus);

        f.Cast<CelestialShot>();

        Assert.Equal(3, f.Stacks(LunarlightMark.Debuff, on: f.Enemy));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(8, 3)]
    public void Highwind_Arrow_Hits_Its_Target_And_Ricochets_To_Up_To_2_More(int enemies, int hits)
    {
        var f = StepFights.Elarion(enemies: enemies);

        f.Cast<HighwindArrow>();
        f.Wait(1.0);

        using var check = new Checks(f);
        check.Equal(hits, f.Damage<HighwindArrow>().Count);
        check.Equal(hits, f.Damage<HighwindArrow>().Select(hit => hit.Target).Distinct().Count());
        check.Equal(1, f.Damage<HighwindArrow>().Count(hit => hit.Target == f.Enemy.Name));
    }

    [Fact]
    public void Highwind_Arrow_Ricochets_Deal_50_Percent_Of_The_First_Hit()
    {
        var f = StepFights.Elarion(enemies: 3).WithoutDamageSpread();

        f.Cast<HighwindArrow>();
        f.Wait(1.0);

        var hits = f.Damage<HighwindArrow>();

        using var check = new Checks(f);
        check.Ratio(0.5, hits[1].Value / hits[0].Value);
        check.Ratio(0.5, hits[2].Value / hits[0].Value);
    }

    [Fact]
    public void Every_Heartseeker_Barrage_Arrow_Deals_The_Same_Damage()
    {
        var f = StepFights.Elarion().WithoutDamageSpread();

        f.Cast<HeartseekerBarrage>();
        f.Wait(1.0);

        var arrows = f.Damage<HeartseekerBarrage>();

        using var check = new Checks(f);
        check.True(arrows.Count > 1);
        for (int i = 1; i < arrows.Count; i++) check.Ratio(1.0, arrows[i].Value / arrows[0].Value, what: $"arrow {i + 1}");
    }

    [Fact]
    public void A_Heartseeker_Barrage_Salvo_Can_Erupt_On_The_Enemies_Near_Its_Target()
    {
        var f = StepFights.Elarion(enemies: 12);
        f.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true
            : key == LunarlightSalvo.EruptProcKey ? true
            : null);
        f.Apply(LunarlightMark.Debuff, stacks: 1, on: f.Enemy);

        f.Cast<HeartseekerBarrage>();
        f.Wait(1.0);

        var eruption = f.Damage("Lunarlight Salvo: Erupt");

        using var check = new Checks(f);
        check.Equal(1, f.Damage("Lunarlight Salvo").Count);
        check.Equal(11, eruption.Count);
        check.Equal(11, eruption.Select(hit => hit.Target).Distinct().Count());
        check.False(eruption.Any(hit => hit.Target == f.Enemy.Name));
    }

    [Fact]
    public void Every_Starfall_Volley_Strike_Hits_Every_Enemy()
    {
        var f = StepFights.Elarion(enemies: 5);

        f.Cast<StarfallVolley>();
        f.Wait(10.0);

        var hitsPerEnemy = f.Damage<StarfallVolley>().GroupBy(hit => hit.Target).Select(g => g.Count()).ToList();

        using var check = new Checks(f);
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
        int aloneHits = aloneScenario.Damage<StarfallVolley>().Count;

        var overlapScenario = StepFights.Elarion();

        overlapScenario.Cast<StarfallVolley>();
        double firstEnd = overlapScenario.CompletedAt("Starfall Volley") + 8.0;
        overlapScenario.ResetCooldown<StarfallVolley>();
        overlapScenario.Cast<StarfallVolley>();
        double secondEnd = overlapScenario.CompletedAt("Starfall Volley") + 8.0;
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
        var f = StepFights.Elarion();

        f.Cast<SkystridersGrace>();
        double start = f.CompletedAt("Skystrider's Grace");

        using var check = new Checks(f);
        check.Equal(0.3, f.Haste());
        f.WaitUntil(start + 19.9);
        check.Equal(0.3, f.Haste());
        f.WaitUntil(start + 20.1);
        check.Equal(0.0, f.Haste());
    }

    [Fact]
    public void Lunarlight_Mark_Marks_Up_To_12_Enemies_With_3_Stacks()
    {
        var f = StepFights.Elarion(enemies: 20);

        f.Cast<LunarlightMark>();

        var stacks = f.Enemies().Select(enemy => f.Stacks(LunarlightMark.Debuff, on: enemy)).ToList();

        using var check = new Checks(f);
        check.Equal(3, f.Stacks(LunarlightMark.Debuff, on: f.Enemy));
        check.Equal(12, stacks.Count(s => s == 3));
        check.Equal(8, stacks.Count(s => s == 0));
    }

    [Fact]
    public void A_Spirit_Refund_Marks_The_Target_With_5_Stacks_And_2_Other_Enemies_With_2()
    {
        var f = StepFights.Elarion(enemies: 4);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true
            : key == LunarlightSalvo.ProcKey ? false
            : null);

        f.Cast<CelestialShot>();
        f.Wait(0.5);

        var others = f.Enemies().Where(enemy => enemy != f.Enemy).Select(enemy => f.Stacks(LunarlightMark.Debuff, on: enemy)).ToList();

        using var check = new Checks(f);
        check.Equal(5, f.Stacks(LunarlightMark.Debuff, on: f.Enemy));
        check.Equal(2, others.Count(s => s == 2));
        check.Equal(1, others.Count(s => s == 0));
    }

    [Fact]
    public void Event_Horizon_Gives_20_Percent_More_Damage_For_20_Seconds()
    {
        var plainScenario = StepFights.Elarion().WithoutDamageSpread();

        plainScenario.Cast<FocusedShot>();
        double plainShotDamage = plainScenario.Damage<FocusedShot>().Single().Value;

        var horizonScenario = StepFights.Elarion().WithoutDamageSpread();
        horizonScenario.Set(Hero.SpiritPoints, 100);

        horizonScenario.Cast<EventHorizon>();
        double start = horizonScenario.CompletedAt("Event Horizon");

        using var check = new Checks(horizonScenario);
        check.True(horizonScenario.Has(EventHorizon.Buff));

        horizonScenario.Cast<FocusedShot>();
        double horizonShotDamage = horizonScenario.Damage<FocusedShot>().Single().Value;
        check.Ratio(1.2, horizonShotDamage / plainShotDamage);

        horizonScenario.WaitUntil(start + 19.9);
        check.True(horizonScenario.Has(EventHorizon.Buff));
        horizonScenario.WaitUntil(start + 20.1);
        check.False(horizonScenario.Has(EventHorizon.Buff));
    }

    [Fact]
    public void Event_Horizon_Cannot_Interrupt_Another_Cast()
    {
        var f = StepFights.Elarion();

        f.Set(Hero.SpiritPoints, 100);

        f.StartCast<FocusedShot>();
        f.Wait(0.5);

        var attempt = f.TryCast<EventHorizon>();
        f.Wait(2.0);

        using var check = new Checks(f);
        check.False(attempt.Succeeded);
        check.True(attempt.Reason?.Contains("already casting") == true, "refused as already casting");
        check.Equal(1, f.Damage<FocusedShot>().Count);
        check.False(f.Has(EventHorizon.Buff));
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(48)]
    public void Multishot_Loses_Damage_Past_12_Enemies(int enemies)
    {
        StepDriver Fight(int n)
        {
            var f = StepFights.Elarion(enemies: n).WithoutDamageSpread();

            f.Cast<Multishot>();
            return f;
        }

        double alone = Fight(1).FirstHitOnEachEnemy("Multishot").Single();
        var crowd = Fight(enemies).FirstHitOnEachEnemy("Multishot");

        double expected = enemies <= 12 ? 1.0 : Math.Sqrt(12.0 / enemies);

        using var check = new Checks();
        check.Equal(enemies, crowd.Count, what: "enemies hit");
        for (int i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(48)]
    public void Starfall_Volley_Loses_Damage_Past_12_Enemies(int enemies)
    {
        StepDriver Fight(int n)
        {
            var f = StepFights.Elarion(enemies: n).WithoutDamageSpread();

            f.Cast<StarfallVolley>();
            f.Wait(1.0);
            return f;
        }

        double alone = Fight(1).FirstHitOnEachEnemy("Starfall Volley").Single();
        var crowd = Fight(enemies).FirstHitOnEachEnemy("Starfall Volley");

        double expected = enemies <= 12 ? 1.0 : Math.Sqrt(12.0 / enemies);

        using var check = new Checks();
        check.Equal(enemies, crowd.Count, what: "enemies hit");
        for (int i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }
}
