using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Tests.Functional;

public class ElarionTalents
{
    private static double PlainMultishotArrow()
    {
        var f = StepFights.Elarion().WithoutDamageSpread();

        f.Cast<Multishot>();
        return f.Damage<Multishot>().First().Value;
    }

    private static List<StepEvent> EmpoweredMultishotArrows(params int[] talents)
    {
        var f = StepFights.Elarion(talents: talents).WithoutDamageSpread();

        f.Cast<SkystridersSupremacy>();
        f.Cast<Multishot>();
        return f.Damage<Multishot>();
    }

    [Fact]
    public void Impending_Heartseeker_Raises_Each_Barrage_Arrow_By_10_Percent_Starting_With_The_First()
    {
        var plainScenario = StepFights.Elarion().WithoutDamageSpread();

        plainScenario.Cast<HeartseekerBarrage>();
        double plainArrowDamage = plainScenario.Damage<HeartseekerBarrage>().First().Value;

        var impendingScenario = StepFights.Elarion().WithoutDamageSpread();
        impendingScenario.Apply(ImpendingHeartseeker.Buff);

        impendingScenario.Cast<HeartseekerBarrage>();
        var arrows = impendingScenario.Damage<HeartseekerBarrage>();

        using var check = new Checks(impendingScenario);
        check.Equal(10, arrows.Count);
        for (int k = 0; k < arrows.Count; k++) check.Ratio(1 + 0.1 * (k + 1), arrows[k].Value / plainArrowDamage, what: $"arrow {k + 1}");
        check.Ratio(15.5, arrows.Sum(arrow => arrow.Value) / plainArrowDamage);
    }

    [Fact]
    public void Impending_Heartseeker_Is_Used_Up_By_One_Barrage()
    {
        var f = StepFights.Elarion().WithoutDamageSpread();
        f.Apply(ImpendingHeartseeker.Buff);

        f.Cast<HeartseekerBarrage>();

        using var check = new Checks(f);
        check.False(f.Has(ImpendingHeartseeker.Buff));

        f.ResetCooldown<HeartseekerBarrage>();
        f.Cast<HeartseekerBarrage>();
        var secondArrows = f.Damage<HeartseekerBarrage>().Skip(10).ToList();
        check.Equal(10, secondArrows.Count);
        for (int i = 1; i < secondArrows.Count; i++) check.Ratio(1.0, secondArrows[i].Value / secondArrows[0].Value, what: $"arrow {i + 1}");
    }

    [Fact]
    public void Impending_Heartseeker_Lasts_15_Seconds()
    {
        var f = StepFights.Elarion();
        f.Apply(ImpendingHeartseeker.Buff);

        f.WaitUntil(14.9);
        Assert.True(f.Has(ImpendingHeartseeker.Buff));
        f.WaitUntil(15.1);
        Assert.False(f.Has(ImpendingHeartseeker.Buff));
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
        var f = StepFights.Elarion(talents: [ImpendingHeartseeker.TalentId]);
        f.Cast<HeartseekerBarrage>();
        f.Apply(CelestialShot.Impetus);

        f.Cast<CelestialShot>();
        f.Wait(1.0);
        double hit = f.Damage<CelestialShot>().Single().Time.TotalSeconds;

        using var check = new Checks(f);
        check.True(f.IsReady<HeartseekerBarrage>());
        f.WaitUntil(hit + 15.0 - 0.1);
        check.True(f.Has(ImpendingHeartseeker.Buff));
        f.WaitUntil(hit + 15.0 + 0.1);
        check.False(f.Has(ImpendingHeartseeker.Buff));
    }

    [Fact]
    public void Fusillade_Adds_20_Percent_Crit_Chance_To_Heartseeker_Barrage_Only()
    {
        var f = StepFights.Elarion(crit: 0.15, talents: [Fusillade.TalentId]);

        f.Cast<FocusedShot>();
        f.Cast<HeartseekerBarrage>();

        using var check = new Checks(f);
        check.Equal(0.15, f.Damage<FocusedShot>().First().CritChance);
        check.Equal(0.35, f.Damage<HeartseekerBarrage>().First().CritChance);
    }

    [Theory]
    [InlineData(false, 2, 0)]
    [InlineData(true, 1, 0)]
    [InlineData(true, 2, 1)]
    [InlineData(true, 3, 1)]
    public void Piercing_Seekers_Makes_Each_Barrage_Arrow_Ricochet_To_1_More_Enemy(bool piercing, int enemies, int ricochetsPerArrow)
    {
        var f = StepFights.Elarion(enemies: enemies, talents: piercing ? [PiercingSeekers.TalentId] : []);

        f.Cast<HeartseekerBarrage>();
        f.Wait(0.5);
        var hits = f.Damage<HeartseekerBarrage>();
        int arrows = hits.Count(hit => hit.Target == f.Enemy.Name);

        using var check = new Checks(f);
        check.Equal(10, arrows);
        check.Equal(arrows * ricochetsPerArrow, hits.Count - arrows, what: "ricochets");
    }

    [Fact]
    public void Piercing_Seekers_Ricochets_Deal_70_Percent_Of_The_Arrow()
    {
        var f = StepFights.Elarion(enemies: 2, talents: [PiercingSeekers.TalentId]).WithoutDamageSpread();

        f.Cast<HeartseekerBarrage>();
        f.Wait(0.5);
        var arrows = f.Damage<HeartseekerBarrage>().Where(hit => hit.Target == f.Enemy.Name).ToList();
        var ricochets = f.Damage<HeartseekerBarrage>().Where(hit => hit.Target != f.Enemy.Name).ToList();

        using var check = new Checks(f);
        check.Equal(arrows.Count, ricochets.Count);
        for (int k = 0; k < ricochets.Count; k++) check.Ratio(0.7, ricochets[k].Value / arrows[k].Value, what: $"ricochet {k + 1}");
    }

    [Theory]
    [InlineData(false, 0.25)]
    [InlineData(true, 0.5)]
    public void Lunar_Fury_Doubles_Heartseeker_Barrages_Salvo_Chance(bool lunarFury, double chance)
    {
        var f = StepFights.Elarion(talents: lunarFury ? [LunarFury.TalentId] : []);
        var procs = f.ForceProcs(key => key == LunarlightSalvo.ProcKey ? false : null);
        f.Apply(LunarlightMark.Debuff, stacks: 1, on: f.Enemy);

        f.Cast<HeartseekerBarrage>();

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
        double plainArrowDamage = plainScenario.Damage<HighwindArrow>().Single().Value;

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
        var f = StepFights.Elarion(enemies: 10, talents: [FinalCrescendo.TalentId]).WithoutDamageSpread();
        var hitsPerCast = new List<int>();

        for (int i = 0; i < 3; i++)
        {
            int before = f.Damage<HighwindArrow>().Count;
            f.Cast<HighwindArrow>();
            f.Wait(1.0);
            hitsPerCast.Add(f.Damage<HighwindArrow>().Count - before);
        }
        var hits = f.Damage<HighwindArrow>();

        using var check = new Checks(f);
        check.Equal(3, hitsPerCast[0]);
        check.Equal(3, hitsPerCast[1]);
        check.Equal(9, hitsPerCast[2]);
        check.Ratio(2.0, hits[6].Value / hits[0].Value);
    }

    [Fact]
    public void Final_Crescendo_Starts_Again_After_The_Empowered_Arrow()
    {
        var f = StepFights.Elarion(talents: [FinalCrescendo.TalentId]);

        using var check = new Checks(f);
        for (int i = 0; i < 3; i++)
        {
            check.Equal(i, f.Stacks(FinalCrescendo.Buff), what: $"stacks before cast {i + 1}");
            f.Cast<HighwindArrow>();
        }
        check.Equal(0, f.Stacks(FinalCrescendo.Buff));
    }

    [Fact]
    public void Resurgent_Winds_And_Final_Crescendo_Multiply()
    {
        var plainScenario = StepFights.Elarion().WithoutDamageSpread();

        plainScenario.Cast<HighwindArrow>();
        plainScenario.Wait(1.0);
        double plainArrowDamage = plainScenario.Damage<HighwindArrow>().Single().Value;

        var bothScenario = StepFights.Elarion(talents: [ResurgentWinds.TalentId, FinalCrescendo.TalentId]).WithoutDamageSpread();
        bothScenario.ForceProcs(key => key == ResurgentWinds.ProcKey ? false : null);

        bothScenario.Cast<HighwindArrow>();
        bothScenario.Cast<HighwindArrow>();
        bothScenario.Apply(ResurgentWinds.Buff);
        bothScenario.Cast<HighwindArrow>();
        bothScenario.Wait(1.0);
        double bothArrowDamage = bothScenario.Damage<HighwindArrow>().Last().Value;

        AssertRatio(3.0, bothArrowDamage / plainArrowDamage);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    public void Strikers_Aim_Gives_2_Percent_Expertise_Per_Ricochet_That_Finds_No_Enemy(int enemies, int stacks)
    {
        var f = StepFights.Elarion(enemies: enemies, talents: [StrikersAim.TalentId]);
        double expertiseBefore = f.Expertise();

        f.Cast<HighwindArrow>();
        f.Wait(0.5);

        using var check = new Checks(f);
        check.Equal(stacks, f.Stacks(StrikersAim.Buff));
        check.Equal(0.02 * stacks, f.Expertise() - expertiseBefore);
    }

    [Fact]
    public void Strikers_Aim_Gives_A_Stack_For_Each_Of_Final_Crescendos_8_Ricochets()
    {
        var f = StepFights.Elarion(talents: [StrikersAim.TalentId, FinalCrescendo.TalentId]);
        f.Apply(FinalCrescendo.Buff, stacks: 2);
        double expertiseBefore = f.Expertise();

        f.Cast<HighwindArrow>();
        f.Wait(0.5);

        using var check = new Checks(f);
        check.Equal(8, f.Stacks(StrikersAim.Buff));
        check.Equal(0.16, f.Expertise() - expertiseBefore);
    }

    [Fact]
    public void Strikers_Aim_Loses_1_Stack_Every_2_Seconds()
    {
        var f = StepFights.Elarion(talents: [StrikersAim.TalentId]);

        f.Cast<HighwindArrow>();
        f.Wait(0.5);
        double gained = f.Damage<HighwindArrow>().Single().Time.TotalSeconds;

        using var check = new Checks(f);
        f.WaitUntil(gained + 2.0 - 0.1);
        check.Equal(2, f.Stacks(StrikersAim.Buff));
        f.WaitUntil(gained + 2.0 + 0.1);
        check.Equal(1, f.Stacks(StrikersAim.Buff));
        f.WaitUntil(gained + 4.0 - 0.1);
        check.Equal(1, f.Stacks(StrikersAim.Buff));
        f.WaitUntil(gained + 4.0 + 0.1);
        check.Equal(0, f.Stacks(StrikersAim.Buff));
    }

    [Fact]
    public void Strikers_Aim_Is_Not_Reapplied_When_The_Missed_Ricochets_Do_Not_Exceed_The_Stacks()
    {
        var f = StepFights.Elarion(haste: 0.5, talents: [StrikersAim.TalentId]);

        f.Cast<HighwindArrow>();
        f.Cast<HighwindArrow>();
        f.Wait(0.5);
        var arrows = f.Damage<HighwindArrow>();
        double firstGained = arrows[0].Time.TotalSeconds;

        using var check = new Checks(f);
        check.True(arrows[1].Time.TotalSeconds < firstGained + 2.0, "the second arrow lands before a stack goes");
        f.WaitUntil(firstGained + 2.0 - 0.1);
        check.Equal(2, f.Stacks(StrikersAim.Buff));
        f.WaitUntil(firstGained + 2.0 + 0.1);
        check.Equal(1, f.Stacks(StrikersAim.Buff));
    }

    [Fact]
    public void Strikers_Aim_Is_Reapplied_When_The_Missed_Ricochets_Exceed_The_Stacks()
    {
        var f = StepFights.Elarion(haste: 0.5, talents: [StrikersAim.TalentId]);

        f.Cast<HighwindArrow>();
        f.WaitUntil(f.Damage<HighwindArrow>().Single().Time.TotalSeconds + 2.1);
        f.Cast<HighwindArrow>();
        f.Wait(0.5);
        double secondGained = f.Damage<HighwindArrow>()[1].Time.TotalSeconds;

        using var check = new Checks(f);
        check.Equal(2, f.Stacks(StrikersAim.Buff));
        f.WaitUntil(secondGained + 2.0 - 0.1);
        check.Equal(2, f.Stacks(StrikersAim.Buff));
        f.WaitUntil(secondGained + 2.0 + 0.1);
        check.Equal(1, f.Stacks(StrikersAim.Buff));
    }

    [Fact]
    public void Fervent_Supremacy_Gives_4_Empowered_Multishots_One_Used_By_Each()
    {
        var f = StepFights.Elarion(talents: [FerventSupremacy.TalentId]);

        f.Cast<SkystridersSupremacy>();

        using var check = new Checks(f);
        check.Equal(4, f.Stacks(FerventSupremacy.Buff));
        foreach (int left in new[] { 3, 2, 1, 0 })
        {
            f.Cast<Multishot>();
            check.Equal(left, f.Stacks(FerventSupremacy.Buff), what: $"charges after a Multishot, {left} expected");
        }
    }

    [Fact]
    public void Fervent_Supremacy_Makes_Multishot_Deal_50_Percent_More()
    {
        double plainArrowDamage = PlainMultishotArrow();
        var ferventArrows = EmpoweredMultishotArrows(FerventSupremacy.TalentId);

        using var check = new Checks();
        check.Equal(3, ferventArrows.Count);
        for (int k = 0; k < ferventArrows.Count; k++) check.Ratio(1.5, ferventArrows[k].Value / plainArrowDamage, what: $"arrow {k + 1}");
    }

    [Theory]
    [InlineData(false, 1.2)]
    [InlineData(true, 1.8)]
    public void Focused_Expanse_Makes_Empowered_Multishots_Deal_20_Percent_More(bool fervent, double ratio)
    {
        int[] talents = fervent ? [FocusedExpanse.TalentId, FerventSupremacy.TalentId] : [FocusedExpanse.TalentId];

        double plainArrowDamage = PlainMultishotArrow();
        var empoweredArrows = EmpoweredMultishotArrows(talents);

        using var check = new Checks();
        check.Equal(3, empoweredArrows.Count);
        for (int k = 0; k < empoweredArrows.Count; k++) check.Ratio(ratio, empoweredArrows[k].Value / plainArrowDamage, what: $"arrow {k + 1}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Supremacy_Empowers_A_Multishot_Before_A_Focused_Expanse_Charge(bool fervent)
    {
        int[] talents = fervent ? [FocusedExpanse.TalentId, FerventSupremacy.TalentId] : [FocusedExpanse.TalentId];
        var f = StepFights.Elarion(talents: talents);
        f.Apply(FocusedExpanse.Buff);
        f.Cast<SkystridersSupremacy>();

        using var check = new Checks(f);
        for (int i = 0; i < (fervent ? 4 : 1); i++)
        {
            f.Cast<Multishot>();
            check.Equal(1, f.Stacks(FocusedExpanse.Buff), what: $"Focused Expanse charges after Multishot {i + 1}");
        }
        check.Equal(fervent ? 0 : 1, f.Stacks(fervent ? FerventSupremacy.Buff : SkystridersSupremacy.Buff), what: "Supremacy stacks left");

        if (!fervent) return;
        f.Cast<Multishot>();
        check.Equal(0, f.Stacks(FocusedExpanse.Buff), what: "Focused Expanse charges after the fifth Multishot");
    }

    [Theory]
    [InlineData("Focused Shot")]
    [InlineData("Celestial Shot")]
    public void Deadly_Focus_Doubles_Focused_Shot_And_Celestial_Shot_Damage(string shot)
    {
        AssertRatio(2.0, ShotDamage(DeadlyFocus.TalentId) / ShotDamage());

        double ShotDamage(params int[] talents)
        {
            var f = StepFights.Elarion(talents: talents).WithoutDamageSpread();

            f.Cast(shot);
            return f.Damage(shot).Single().Value;
        }
    }

    [Fact]
    public void Lunarlight_Affinity_Adds_20_Percent_Crit_Chance_To_Lunarlight_Salvo()
    {
        var f = StepFights.Elarion(crit: 0.15, talents: [LunarlightAffinity.TalentId]);
        f.ForceProcs(key => key == LunarlightSalvo.ProcKey ? true : null);
        f.Apply(LunarlightMark.Debuff, stacks: 3, on: f.Enemy);

        f.Cast<FocusedShot>();

        Assert.Equal(0.35, f.Damage("Lunarlight Salvo").First().CritChance, 1e-9);
    }

    [Fact]
    public void Lunarlight_Affinity_Starfall_Volley_Salvos_Do_Not_Take_A_Stack()
    {
        var f = StepFights.Elarion(talents: [LunarlightAffinity.TalentId]);
        f.ForceProcs(key => key == LunarlightSalvo.KeptMarkProcKey ? true : null);
        f.Apply(LunarlightMark.Debuff, stacks: 1, on: f.Enemy);

        f.Cast<StarfallVolley>();
        f.Wait(10.0);

        using var check = new Checks(f);
        check.True(f.Damage("Lunarlight Salvo").Count > 1);
        check.Equal(1, f.Stacks(LunarlightMark.Debuff, on: f.Enemy));
    }

    [Theory]
    [InlineData(0.20, 0.35)]
    [InlineData(0.29, 0.35)]
    [InlineData(0.31, 0.15)]
    [InlineData(1.00, 0.15)]
    public void Last_Lights_Adds_20_Percent_Crit_Chance_Below_30_Percent_Health(double health, double critChance)
    {
        var f = StepFights.Elarion(crit: 0.15, talents: [LastLights.TalentId]);
        f.SetHealth(health);

        f.Cast<FocusedShot>();

        Assert.Equal(critChance, f.Damage<FocusedShot>().First().CritChance, 1e-9);
    }
}
