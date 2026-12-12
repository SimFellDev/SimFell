using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Tests.Functional;

public class ElarionTalents
{
    private static double PlainMultishotArrow()
    {
        var fight = StepFights.Elarion().WithoutDamageSpread();

        fight.Cast<Multishot>();
        return fight.Damage<Multishot>().First().Value;
    }

    private static List<StepEvent> EmpoweredMultishotArrows(params int[] talents)
    {
        var fight = StepFights.Elarion(talents: talents).WithoutDamageSpread();

        fight.Cast<SkystridersSupremacy>();
        fight.Cast<Multishot>();
        return fight.Damage<Multishot>();
    }

    [Fact]
    public void Impending_Heartseeker_Raises_Each_Barrage_Arrow_By_10_Percent_Starting_With_The_First()
    {
        var plainScenario = StepFights.Elarion().WithoutDamageSpread();

        plainScenario.Cast<HeartseekerBarrage>();
        var plainArrowDamage = plainScenario.Damage<HeartseekerBarrage>().First().Value;

        var impendingScenario = StepFights.Elarion().WithoutDamageSpread();
        impendingScenario.Apply(ImpendingHeartseeker.Buff);

        impendingScenario.Cast<HeartseekerBarrage>();
        var arrows = impendingScenario.Damage<HeartseekerBarrage>();

        using var check = new Checks(impendingScenario);
        check.Equal(10, arrows.Count);
        for (var k = 0; k < arrows.Count; k++) check.Ratio(1 + 0.1 * (k + 1), arrows[k].Value / plainArrowDamage, what: $"arrow {k + 1}");
        check.Ratio(15.5, arrows.Sum(arrow => arrow.Value) / plainArrowDamage);
    }

    [Fact]
    public void Impending_Heartseeker_Is_Used_Up_By_One_Barrage()
    {
        var fight = StepFights.Elarion().WithoutDamageSpread();
        fight.Apply(ImpendingHeartseeker.Buff);

        fight.Cast<HeartseekerBarrage>();

        using var check = new Checks(fight);
        check.False(fight.Has(ImpendingHeartseeker.Buff));

        fight.ResetCooldown<HeartseekerBarrage>();
        fight.Cast<HeartseekerBarrage>();
        var secondArrows = fight.Damage<HeartseekerBarrage>().Skip(10).ToList();
        check.Equal(10, secondArrows.Count);
        for (var i = 1; i < secondArrows.Count; i++) check.Ratio(1.0, secondArrows[i].Value / secondArrows[0].Value, what: $"arrow {i + 1}");
    }

    [Fact]
    public void Impending_Heartseeker_Lasts_15_Seconds()
    {
        var fight = StepFights.Elarion();
        fight.Apply(ImpendingHeartseeker.Buff);

        fight.WaitUntil(14.9);
        Assert.True(fight.Has(ImpendingHeartseeker.Buff));
        fight.WaitUntil(15.1);
        Assert.False(fight.Has(ImpendingHeartseeker.Buff));
    }

    [Fact]
    public void A_Celestial_Shot_Using_Impetus_Resets_The_Barrage_And_Gives_Impending_Heartseeker()
    {
        var plainScenario = StepFights.Elarion();

        plainScenario.Cast<HeartseekerBarrage>();
        plainScenario.Apply(CelestialShot.Impetus);
        plainScenario.Cast<CelestialShot>();

        using var check = new Checks(plainScenario);
        check.False(plainScenario.IsReady<HeartseekerBarrage>());
        check.False(plainScenario.Has(ImpendingHeartseeker.Buff));

        var impendingScenario = StepFights.Elarion(talents: [ImpendingHeartseeker.TalentId]);

        impendingScenario.Cast<HeartseekerBarrage>();
        impendingScenario.Apply(CelestialShot.Impetus);
        impendingScenario.Cast<CelestialShot>();

        check.True(impendingScenario.IsReady<HeartseekerBarrage>());
        check.True(impendingScenario.Has(ImpendingHeartseeker.Buff));
    }

    [Fact]
    public void The_Barrage_Resets_And_Impending_Heartseeker_Starts_When_The_Celestial_Shot_Hits()
    {
        var fight = StepFights.Elarion(talents: [ImpendingHeartseeker.TalentId]);
        fight.Cast<HeartseekerBarrage>();
        fight.Apply(CelestialShot.Impetus);

        fight.Cast<CelestialShot>();
        fight.Wait(1.0);
        var hit = fight.Damage<CelestialShot>().Single().Time.TotalSeconds;

        using var check = new Checks(fight);
        check.True(fight.IsReady<HeartseekerBarrage>());
        fight.WaitUntil(hit + 15.0 - 0.1);
        check.True(fight.Has(ImpendingHeartseeker.Buff));
        fight.WaitUntil(hit + 15.0 + 0.1);
        check.False(fight.Has(ImpendingHeartseeker.Buff));
    }

    [Fact]
    public void Fusillade_Adds_20_Percent_Crit_Chance_To_Heartseeker_Barrage_Only()
    {
        var fight = StepFights.Elarion(crit: 0.15, talents: [Fusillade.TalentId]);

        fight.Cast<FocusedShot>();
        fight.Cast<HeartseekerBarrage>();

        using var check = new Checks(fight);
        check.Equal(0.15, fight.Damage<FocusedShot>().First().CritChance);
        check.Equal(0.35, fight.Damage<HeartseekerBarrage>().First().CritChance);
    }

    [Theory]
    [InlineData(false, 2, 0)]
    [InlineData(true, 1, 0)]
    [InlineData(true, 2, 1)]
    [InlineData(true, 3, 1)]
    public void Piercing_Seekers_Makes_Each_Barrage_Arrow_Ricochet_To_1_More_Enemy(bool piercing, int enemies, int ricochetsPerArrow)
    {
        var fight = StepFights.Elarion(enemies: enemies, talents: piercing ? [PiercingSeekers.TalentId] : []);

        fight.Cast<HeartseekerBarrage>();
        fight.Wait(0.5);
        var hits = fight.Damage<HeartseekerBarrage>();
        var arrows = hits.Count(hit => hit.Target == fight.Enemy.Name);

        using var check = new Checks(fight);
        check.Equal(10, arrows);
        check.Equal(arrows * ricochetsPerArrow, hits.Count - arrows, what: "ricochets");
    }

    [Fact]
    public void Piercing_Seekers_Ricochets_Deal_70_Percent_Of_The_Arrow()
    {
        var fight = StepFights.Elarion(enemies: 2, talents: [PiercingSeekers.TalentId]).WithoutDamageSpread();

        fight.Cast<HeartseekerBarrage>();
        fight.Wait(0.5);
        var arrows = fight.Damage<HeartseekerBarrage>().Where(hit => hit.Target == fight.Enemy.Name).ToList();
        var ricochets = fight.Damage<HeartseekerBarrage>().Where(hit => hit.Target != fight.Enemy.Name).ToList();

        using var check = new Checks(fight);
        check.Equal(arrows.Count, ricochets.Count);
        for (var k = 0; k < ricochets.Count; k++) check.Ratio(0.7, ricochets[k].Value / arrows[k].Value, what: $"ricochet {k + 1}");
    }

    [Theory]
    [InlineData(false, 0.25)]
    [InlineData(true, 0.5)]
    public void Lunar_Fury_Doubles_Heartseeker_Barrages_Salvo_Chance(bool lunarFury, double chance)
    {
        var fight = StepFights.Elarion(talents: lunarFury ? [LunarFury.TalentId] : []);
        var procs = fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? false : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);

        fight.Cast<HeartseekerBarrage>();

        Assert.Equal(chance, procs.ChancesOf(LunarlightSalvo.ProcKey)[0], 1e-9);
    }

    [Fact]
    public void Lethal_Shots_Gives_Highwind_Arrow_A_40_Percent_Chance_Of_100_Percent_More_Crit_Chance()
    {
        var missScenario = StepFights.Elarion(talents: [LethalShots.TalentId]);
        var missProcs = missScenario.ForceProcs(key => key == LethalShots.ProcKey ? false : null);

        missScenario.Cast<HighwindArrow>();

        var procScenario = StepFights.Elarion(talents: [LethalShots.TalentId]);
        procScenario.ForceProcs(key => key == LethalShots.ProcKey ? true : null);

        procScenario.Cast<HighwindArrow>();

        using var check = new Checks(procScenario);
        check.Equal(0.4, missProcs.ChancesOf(LethalShots.ProcKey).Single());
        check.Equal(0.0, missScenario.Damage<HighwindArrow>().First().CritChance);
        check.Equal(1.0, procScenario.Damage<HighwindArrow>().First().CritChance);
    }

    [Fact]
    public void Resurgent_Winds_Makes_The_Next_Highwind_Arrow_Deal_50_Percent_More()
    {
        var plainScenario = StepFights.Elarion().WithoutDamageSpread();

        plainScenario.Cast<HighwindArrow>();
        plainScenario.Wait(1.0);
        var plainArrowDamage = plainScenario.Damage<HighwindArrow>().Single().Value;

        var windsScenario = StepFights.Elarion(talents: [ResurgentWinds.TalentId]).WithoutDamageSpread();
        windsScenario.ForceProcs(key => key == ResurgentWinds.ProcKey ? false : null);
        windsScenario.Apply(ResurgentWinds.Buff);

        windsScenario.Cast<HighwindArrow>();
        windsScenario.Cast<HighwindArrow>();
        windsScenario.Wait(1.0);
        var windsArrows = windsScenario.Damage<HighwindArrow>();

        using var check = new Checks(windsScenario);
        check.Equal(2, windsArrows.Count);
        check.Ratio(1.5, windsArrows[0].Value / plainArrowDamage);
        check.Ratio(1.0, windsArrows[1].Value / plainArrowDamage);
    }

    [Fact]
    public void Final_Crescendo_Makes_Every_3rd_Highwind_Arrow_Deal_Double_And_Strike_9_Enemies()
    {
        var fight = StepFights.Elarion(enemies: 10, talents: [FinalCrescendo.TalentId]).WithoutDamageSpread();
        var hitsPerCast = new List<int>();

        for (var i = 0; i < 3; i++)
        {
            var before = fight.Damage<HighwindArrow>().Count;
            fight.Cast<HighwindArrow>();
            fight.Wait(1.0);
            hitsPerCast.Add(fight.Damage<HighwindArrow>().Count - before);
        }
        var hits = fight.Damage<HighwindArrow>();

        using var check = new Checks(fight);
        check.Equal(3, hitsPerCast[0]);
        check.Equal(3, hitsPerCast[1]);
        check.Equal(9, hitsPerCast[2]);
        check.Ratio(2.0, hits[6].Value / hits[0].Value);
    }

    [Fact]
    public void Final_Crescendo_Starts_Again_After_The_Empowered_Arrow()
    {
        var fight = StepFights.Elarion(talents: [FinalCrescendo.TalentId]);

        using var check = new Checks(fight);
        for (var i = 0; i < 3; i++)
        {
            check.Equal(i, fight.Stacks(FinalCrescendo.Buff), what: $"stacks before cast {i + 1}");
            fight.Cast<HighwindArrow>();
        }
        check.Equal(0, fight.Stacks(FinalCrescendo.Buff));
    }

    [Fact]
    public void Resurgent_Winds_And_Final_Crescendo_Multiply()
    {
        var plainScenario = StepFights.Elarion().WithoutDamageSpread();

        plainScenario.Cast<HighwindArrow>();
        plainScenario.Wait(1.0);
        var plainArrowDamage = plainScenario.Damage<HighwindArrow>().Single().Value;

        var bothScenario = StepFights.Elarion(talents: [ResurgentWinds.TalentId, FinalCrescendo.TalentId]).WithoutDamageSpread();
        bothScenario.ForceProcs(key => key == ResurgentWinds.ProcKey ? false : null);

        bothScenario.Cast<HighwindArrow>();
        bothScenario.Cast<HighwindArrow>();
        bothScenario.Apply(ResurgentWinds.Buff);
        bothScenario.Cast<HighwindArrow>();
        bothScenario.Wait(1.0);
        var bothArrowDamage = bothScenario.Damage<HighwindArrow>().Last().Value;

        AssertRatio(3.0, bothArrowDamage / plainArrowDamage);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    public void Strikers_Aim_Gives_2_Percent_Expertise_Per_Ricochet_That_Finds_No_Enemy(int enemies, int stacks)
    {
        var fight = StepFights.Elarion(enemies: enemies, talents: [StrikersAim.TalentId]);
        var expertiseBefore = fight.Expertise();

        fight.Cast<HighwindArrow>();
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(stacks, fight.Stacks(StrikersAim.Buff));
        check.Equal(0.02 * stacks, fight.Expertise() - expertiseBefore);
    }

    [Fact]
    public void Strikers_Aim_Gives_A_Stack_For_Each_Of_Final_Crescendos_8_Ricochets()
    {
        var fight = StepFights.Elarion(talents: [StrikersAim.TalentId, FinalCrescendo.TalentId]);
        fight.Apply(FinalCrescendo.Buff, stacks: 2);
        var expertiseBefore = fight.Expertise();

        fight.Cast<HighwindArrow>();
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(8, fight.Stacks(StrikersAim.Buff));
        check.Equal(0.16, fight.Expertise() - expertiseBefore);
    }

    [Fact]
    public void Strikers_Aim_Loses_1_Stack_Every_2_Seconds()
    {
        var fight = StepFights.Elarion(talents: [StrikersAim.TalentId]);

        fight.Cast<HighwindArrow>();
        fight.Wait(0.5);
        var gained = fight.Damage<HighwindArrow>().Single().Time.TotalSeconds;

        using var check = new Checks(fight);
        fight.WaitUntil(gained + 2.0 - 0.1);
        check.Equal(2, fight.Stacks(StrikersAim.Buff));
        fight.WaitUntil(gained + 2.0 + 0.1);
        check.Equal(1, fight.Stacks(StrikersAim.Buff));
        fight.WaitUntil(gained + 4.0 - 0.1);
        check.Equal(1, fight.Stacks(StrikersAim.Buff));
        fight.WaitUntil(gained + 4.0 + 0.1);
        check.Equal(0, fight.Stacks(StrikersAim.Buff));
    }

    [Fact]
    public void Strikers_Aim_Is_Not_Reapplied_When_The_Missed_Ricochets_Do_Not_Exceed_The_Stacks()
    {
        var fight = StepFights.Elarion(haste: 0.5, talents: [StrikersAim.TalentId]);

        fight.Cast<HighwindArrow>();
        fight.Cast<HighwindArrow>();
        fight.Wait(0.5);
        var arrows = fight.Damage<HighwindArrow>();
        var firstGained = arrows[0].Time.TotalSeconds;

        using var check = new Checks(fight);
        check.True(arrows[1].Time.TotalSeconds < firstGained + 2.0, "the second arrow lands before a stack goes");
        fight.WaitUntil(firstGained + 2.0 - 0.1);
        check.Equal(2, fight.Stacks(StrikersAim.Buff));
        fight.WaitUntil(firstGained + 2.0 + 0.1);
        check.Equal(1, fight.Stacks(StrikersAim.Buff));
    }

    [Fact]
    public void Strikers_Aim_Is_Reapplied_When_The_Missed_Ricochets_Exceed_The_Stacks()
    {
        var fight = StepFights.Elarion(haste: 0.5, talents: [StrikersAim.TalentId]);

        fight.Cast<HighwindArrow>();
        fight.WaitUntil(fight.Damage<HighwindArrow>().Single().Time.TotalSeconds + 2.1);
        fight.Cast<HighwindArrow>();
        fight.Wait(0.5);
        var secondGained = fight.Damage<HighwindArrow>()[1].Time.TotalSeconds;

        using var check = new Checks(fight);
        check.Equal(2, fight.Stacks(StrikersAim.Buff));
        fight.WaitUntil(secondGained + 2.0 - 0.1);
        check.Equal(2, fight.Stacks(StrikersAim.Buff));
        fight.WaitUntil(secondGained + 2.0 + 0.1);
        check.Equal(1, fight.Stacks(StrikersAim.Buff));
    }

    [Fact]
    public void Fervent_Supremacy_Gives_4_Empowered_Multishots_One_Used_By_Each()
    {
        var fight = StepFights.Elarion(talents: [FerventSupremacy.TalentId]);

        fight.Cast<SkystridersSupremacy>();

        using var check = new Checks(fight);
        check.Equal(4, fight.Stacks(FerventSupremacy.Buff));
        foreach (var left in new[] { 3, 2, 1, 0 })
        {
            fight.Cast<Multishot>();
            check.Equal(left, fight.Stacks(FerventSupremacy.Buff), what: $"charges after a Multishot, {left} expected");
        }
    }

    [Fact]
    public void Fervent_Supremacy_Makes_Multishot_Deal_50_Percent_More()
    {
        var plainArrowDamage = PlainMultishotArrow();
        var ferventArrows = EmpoweredMultishotArrows(FerventSupremacy.TalentId);

        using var check = new Checks();
        check.Equal(3, ferventArrows.Count);
        for (var k = 0; k < ferventArrows.Count; k++) check.Ratio(1.5, ferventArrows[k].Value / plainArrowDamage, what: $"arrow {k + 1}");
    }

    [Theory]
    [InlineData(false, 1.2)]
    [InlineData(true, 1.8)]
    public void Focused_Expanse_Makes_Empowered_Multishots_Deal_20_Percent_More(bool fervent, double ratio)
    {
        int[] talents = fervent ? [FocusedExpanse.TalentId, FerventSupremacy.TalentId] : [FocusedExpanse.TalentId];

        var plainArrowDamage = PlainMultishotArrow();
        var empoweredArrows = EmpoweredMultishotArrows(talents);

        using var check = new Checks();
        check.Equal(3, empoweredArrows.Count);
        for (var k = 0; k < empoweredArrows.Count; k++) check.Ratio(ratio, empoweredArrows[k].Value / plainArrowDamage, what: $"arrow {k + 1}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Supremacy_Empowers_A_Multishot_Before_A_Focused_Expanse_Charge(bool fervent)
    {
        int[] talents = fervent ? [FocusedExpanse.TalentId, FerventSupremacy.TalentId] : [FocusedExpanse.TalentId];
        var fight = StepFights.Elarion(talents: talents);
        fight.Apply(FocusedExpanse.Buff);
        fight.Cast<SkystridersSupremacy>();

        using var check = new Checks(fight);
        for (var i = 0; i < (fervent ? 4 : 1); i++)
        {
            fight.Cast<Multishot>();
            check.Equal(1, fight.Stacks(FocusedExpanse.Buff), what: $"Focused Expanse charges after Multishot {i + 1}");
        }
        check.Equal(fervent ? 0 : 1, fight.Stacks(fervent ? FerventSupremacy.Buff : SkystridersSupremacy.Buff), what: "Supremacy stacks left");

        if (!fervent) return;
        fight.Cast<Multishot>();
        check.Equal(0, fight.Stacks(FocusedExpanse.Buff), what: "Focused Expanse charges after the fifth Multishot");
    }

    [Theory]
    [InlineData("Focused Shot")]
    [InlineData("Celestial Shot")]
    public void Deadly_Focus_Doubles_Focused_Shot_And_Celestial_Shot_Damage(string shot)
    {
        AssertRatio(2.0, ShotDamage(DeadlyFocus.TalentId) / ShotDamage());

        double ShotDamage(params int[] talents)
        {
            var fight = StepFights.Elarion(talents: talents).WithoutDamageSpread();

            fight.Cast(shot);
            return fight.Damage(shot).Single().Value;
        }
    }

    [Fact]
    public void Lunarlight_Affinity_Adds_20_Percent_Crit_Chance_To_Lunarlight_Salvo()
    {
        var fight = StepFights.Elarion(crit: 0.15, talents: [LunarlightAffinity.TalentId]);
        fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 3, on: fight.Enemy);

        fight.Cast<FocusedShot>();

        Assert.Equal(0.35, fight.Damage("Lunarlight Salvo").First().CritChance, 1e-9);
    }

    [Fact]
    public void Lunarlight_Affinity_Starfall_Volley_Salvos_Do_Not_Take_A_Stack()
    {
        var fight = StepFights.Elarion(talents: [LunarlightAffinity.TalentId]);
        fight.ForceProcs(key => key == LunarlightSalvo.KeptMarkProcKey ? true : null);
        fight.Apply(LunarlightMark.Debuff, stacks: 1, on: fight.Enemy);

        fight.Cast<StarfallVolley>();
        fight.Wait(10.0);

        using var check = new Checks(fight);
        check.True(fight.Damage("Lunarlight Salvo").Count > 1);
        check.Equal(1, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
    }

    [Theory]
    [InlineData(0.20, 0.35)]
    [InlineData(0.29, 0.35)]
    [InlineData(0.31, 0.15)]
    [InlineData(1.00, 0.15)]
    public void Last_Lights_Adds_20_Percent_Crit_Chance_Below_30_Percent_Health(double health, double critChance)
    {
        var fight = StepFights.Elarion(crit: 0.15, talents: [LastLights.TalentId]);
        fight.SetHealth(health);

        fight.Cast<FocusedShot>();

        Assert.Equal(critChance, fight.Damage<FocusedShot>().First().CritChance, 1e-9);
    }
}
