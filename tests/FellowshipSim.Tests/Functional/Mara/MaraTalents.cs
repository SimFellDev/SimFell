using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Tests.Functional;

public class MaraTalents
{
    private static double PlainQueensFang()
    {
        var f = StepFights.Mara().WithoutDamageSpread();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();
        return f.Damage<QueensFang>().First().Value;
    }

    private static double PlainArachnidAssault()
    {
        var f = StepFights.Mara().WithoutDamageSpread();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<ArachnidAssault>();
        return f.Damage<ArachnidAssault>().First().Value;
    }

    [Fact]
    public void Assassins_Guile_Raises_Finisher_Damage_By_40_Percent_For_5_Seconds()
    {
        double plainDamage = PlainQueensFang();
        var f = StepFights.Mara(talents: [AssassinsGuile.TalentId]).WithoutDamageSpread();

        f.Cast<BroodingShadows>();
        f.Cast<StealthSkitteringBlades>();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();
        f.Wait(6);
        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();

        var hits = f.Damage<QueensFang>();
        using var check = new Checks(f);
        check.Ratio(1.4, hits[0].Value / plainDamage);
        check.Ratio(1.0, hits[1].Value / plainDamage);
    }

    [Fact]
    public void Feed_The_Queen_Raises_The_Next_Queens_Fang_By_12_Percent_Per_Stack()
    {
        double plainDamage = PlainQueensFang();
        var f = StepFights.Mara(enemies: 3, talents: [FeedTheQueen.TalentId]).WithoutDamageSpread();

        f.Cast<SkitteringBlades>();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();

        var hits = f.Damage<QueensFang>();
        using var check = new Checks(f);
        check.Ratio(1.36, hits[0].Value / plainDamage);
        check.Ratio(1.0, hits[1].Value / plainDamage);
    }

    [Fact]
    public void Malevolence_Doubles_The_Other_Finisher_After_Each_Finisher()
    {
        double plainFangDamage = PlainQueensFang();
        double plainAssaultDamage = PlainArachnidAssault();
        var f = StepFights.Mara(talents: [Malevolence.TalentId]).WithoutDamageSpread();

        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<ArachnidAssault>();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();

        using var check = new Checks(f);
        check.Ratio(1.0, f.Damage<QueensFang>()[0].Value / plainFangDamage);
        check.Ratio(2.0, f.Damage<ArachnidAssault>()[0].Value / plainAssaultDamage);
        check.Ratio(2.0, f.Damage<QueensFang>()[1].Value / plainFangDamage);
    }

    [Fact]
    public void Deadly_Scheme_Gives_The_Next_Finisher_100_Percent_Crit_After_200_Energy_Spent()
    {
        var f = StepFights.Mara(talents: [DeadlyScheme.TalentId]);

        for (int backstab = 0; backstab < 10; backstab++) f.Cast<Backstab>();
        f.Set(Mara.ComboPoints, 3);

        f.Cast<QueensFang>();
        f.Set(Mara.ComboPoints, 3);
        f.Cast<QueensFang>();

        var hits = f.Damage<QueensFang>();
        using var check = new Checks(f);
        check.Equal(1.0, hits[0].CritChance, 1e-9);
        check.Equal(0.0, hits[1].CritChance, 1e-9);
    }

    [Fact]
    public void Deadly_Scheme_Needs_40_Stacks()
    {
        var f = StepFights.Mara(talents: [DeadlyScheme.TalentId]);

        for (int backstab = 0; backstab < 9; backstab++) f.Cast<Backstab>();
        f.Set(Mara.ComboPoints, 3);

        f.Cast<QueensFang>();

        Assert.Equal(0.0, f.Damage<QueensFang>()[0].CritChance, 1e-9);
    }

    [Fact]
    public void Arachnid_Onslaught_Raises_Arachnid_Assault_By_20_Percent_Against_A_Bleeding_Enemy()
    {
        double plainDamage = PlainArachnidAssault();
        var f = StepFights.Mara(talents: [ArachnidOnslaught.TalentId]).WithoutDamageSpread();
        f.Set(Mara.ComboPoints, 1);

        f.Cast<HemorrhagingStrike>();
        f.Set(Mara.ComboPoints, 3);

        f.Cast<ArachnidAssault>();

        AssertRatio(1.2, f.Damage<ArachnidAssault>().First().Value / plainDamage);
    }

    [Fact]
    public void Maidens_Doom_Raises_Maiden_Of_Deaths_Bonus_To_40_Percent_On_Low_Enemies()
    {
        var f = StepFights.Mara(enemies: 2, talents: [MaidensDoom.TalentId]).WithoutDamageSpread();
        var weak = f.Enemies()[1];
        f.SetHealth(0.2, on: weak);

        f.Cast<MaidenOfDeath>();

        f.Cast<SkitteringBlades>();

        var hits = f.Damage<SkitteringBlades>();
        double healthyDamage = hits.First(hit => hit.Target == f.Enemy.Name).Value;
        double lowDamage = hits.First(hit => hit.Target == weak.Name).Value;
        AssertRatio(1.4 / 1.2, lowDamage / healthyDamage);
    }

    [Fact]
    public void Puncture_Gives_Widows_Bite_100_Percent_Crit_Chance()
    {
        var f = StepFights.Mara(talents: [Puncture.TalentId]);

        f.Cast<WidowsBite>();

        Assert.All(f.Damage<WidowsBite>(), hit => Assert.Equal(1.0, hit.CritChance, 1e-9));
    }

    [Theory]
    [InlineData(1, 0.05)]
    [InlineData(3, 0.07)]
    [InlineData(7, 0.10)]
    public void Red_Ledger_Gives_5_Percent_Crit_Plus_1_Per_Further_Bleeding_Enemy_Up_To_10(int bleeding, double crit)
    {
        var f = StepFights.Mara(enemies: bleeding, talents: [RedLedger.TalentId]);

        foreach (var enemy in f.Enemies())
        {
            f.Set(Mara.Energy, 200);
            f.Set(Mara.ComboPoints, 1);
            f.Cast<HemorrhagingStrike>(enemy);
            f.Wait(1.1);
        }

        f.Cast<SkitteringBlades>();

        Assert.Equal(crit, f.Damage<SkitteringBlades>().Last().CritChance, 1e-9);
    }

    [Fact]
    public void Bloodrush_Makes_The_Bleed_Tick_20_Percent_Faster()
    {
        var f = StepFights.Mara(talents: [Bloodrush.TalentId]);
        f.Set(Mara.ComboPoints, 1);

        f.Cast<HemorrhagingStrike>();

        f.Wait(8);

        var ticks = f.Damage("Hemorrhage");
        using var check = new Checks(f);
        check.True(ticks.Count >= 3);
        check.Seconds(2.5, (ticks[1].Time - ticks[0].Time).TotalSeconds);
    }

    [Fact]
    public void Gushing_Blood_Spreads_The_Bleed_To_4_More_Enemies_During_Maiden_Of_Death()
    {
        var f = StepFights.Mara(enemies: 7, talents: [GushingBlood.TalentId]);

        f.Cast<MaidenOfDeath>();
        f.Set(Mara.ComboPoints, 1);

        f.Cast<HemorrhagingStrike>();

        Assert.Equal(5, f.MaraOf().Hemorrhage.ActiveCount(f.Context));
    }

    [Fact]
    public void Gushing_Blood_Copies_Last_As_Long_As_The_Struck_Enemys_Bleed()
    {
        var f = StepFights.Mara(enemies: 3, talents: [GushingBlood.TalentId]);
        var others = f.Enemies().Where(enemy => enemy != f.Enemy).ToList();

        f.Set(Mara.ComboPoints, 1);
        f.Cast<HemorrhagingStrike>();
        double firstEnd = f.CompletedAt("Hemorrhaging Strike") + 15;
        f.Cast<MaidenOfDeath>();
        f.Set(Mara.ComboPoints, 1);
        f.Cast<HemorrhagingStrike>();
        double struck = f.CompletedAt("Hemorrhaging Strike");
        double end = struck + 15 + Math.Min(firstEnd - struck, 0.3 * 15);

        f.WaitUntil(end - 0.1);

        using var check = new Checks(f);
        check.True(f.HasDebuff("Hemorrhage", on: f.Enemy));
        foreach (var enemy in others) check.True(f.HasDebuff("Hemorrhage", on: enemy), what: "a copy before the struck enemy's bleed ends");

        f.WaitUntil(end + 0.1);

        check.False(f.HasDebuff("Hemorrhage", on: f.Enemy));
        foreach (var enemy in others) check.False(f.HasDebuff("Hemorrhage", on: enemy), what: "a copy after the struck enemy's bleed ends");
    }

    [Fact]
    public void Gushing_Blood_Keeps_The_30_Percent_Carry_Over_On_Every_Bleeding_Enemy()
    {
        var f = StepFights.Mara(enemies: 2, talents: [GushingBlood.TalentId]);
        var struck = f.Enemies()[0];
        var other = f.Enemies()[1];

        f.Set(Mara.ComboPoints, 6);
        f.Cast<HemorrhagingStrike>(struck);
        f.Set(Mara.ComboPoints, 6);
        f.Cast<HemorrhagingStrike>(other);
        f.Cast<MaidenOfDeath>();
        f.Set(Mara.ComboPoints, 6);
        f.Cast<HemorrhagingStrike>(struck);
        double end = f.CompletedAt("Hemorrhaging Strike") + 39;

        f.WaitUntil(end - 0.1);

        using var check = new Checks(f);
        check.True(f.HasDebuff("Hemorrhage", on: struck));
        check.True(f.HasDebuff("Hemorrhage", on: other));

        f.WaitUntil(end + 0.1);

        check.False(f.HasDebuff("Hemorrhage", on: struck));
        check.False(f.HasDebuff("Hemorrhage", on: other));
    }

    [Fact]
    public void Gushing_Blood_Restarts_The_Bleeds_Ticks_On_Each_Strike_During_Maiden_Of_Death()
    {
        var f = StepFights.Mara(talents: [GushingBlood.TalentId]);

        f.Cast<MaidenOfDeath>();
        while (f.Has(MaidenOfDeath.Buff))
        {
            f.FillResources();
            f.Cast<HemorrhagingStrike>();
        }
        double last = f.CompletedAt("Hemorrhaging Strike");
        f.Wait(3.5);

        var ticks = f.Damage("Hemorrhage");
        using var check = new Checks(f);
        check.Equal(1, ticks.Count);
        check.Seconds(last + 3, ticks[0].Time.TotalSeconds);
    }

    [Fact]
    public void Gushing_Blood_Raises_The_Bleed_By_50_Percent_On_Top_Of_Seething_Poison()
    {
        var plainScenario = StepFights.Mara().WithoutDamageSpread();
        plainScenario.Set(Mara.ComboPoints, 1);

        plainScenario.Cast<HemorrhagingStrike>();
        plainScenario.Wait(4);
        double plainBleedDamage = plainScenario.Damage("Hemorrhage").First().Value;

        var gushingScenario = StepFights.Mara(talents: [GushingBlood.TalentId]).WithoutDamageSpread();

        gushingScenario.Cast<BroodingShadows>();
        gushingScenario.Cast<WidowsBite>();
        gushingScenario.Set(Mara.ComboPoints, 1);
        gushingScenario.Cast<HemorrhagingStrike>();
        gushingScenario.Wait(4);
        double gushingBleedDamage = gushingScenario.Damage("Hemorrhage").First().Value;

        AssertRatio(1.8, gushingBleedDamage / plainBleedDamage);
    }

    [Fact]
    public void Caustic_Wounds_Has_A_30_Percent_Chance_On_A_Bleeding_Enemy()
    {
        var f = StepFights.Mara(talents: [CausticWounds.TalentId]);
        var procs = f.ForceProcs(key => key == CausticWounds.ProcKey ? true : null);

        f.Cast<Backstab>();

        Assert.Empty(procs.ChancesOf(CausticWounds.ProcKey));

        f.Set(Mara.ComboPoints, 1);
        f.Cast<HemorrhagingStrike>();

        f.Cast<Backstab>();

        using var check = new Checks(f);
        check.Equal(0.3, procs.ChancesOf(CausticWounds.ProcKey).Single());
        check.Equal(1, f.Damage("Caustic Poison").Count);
    }

    [Fact]
    public void Seething_Burst_Has_A_20_Percent_Chance_To_Erupt_For_150_Percent()
    {
        var f = StepFights.Mara(talents: [SeethingBurst.TalentId]).WithoutDamageSpread();
        var procs = f.ForceProcs(key => key == SeethingBurst.ProcKey ? true : null);

        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>();

        f.Wait(2.5);

        double tickDamage = f.Damage("Seething Poison").First().Value;
        double burstDamage = f.Damage("Seething Burst").First().Value;
        using var check = new Checks(f);
        foreach (double chance in procs.ChancesOf(SeethingBurst.ProcKey))
            check.Equal(0.2, chance, what: "a Seething Burst roll's chance");
        check.Ratio(1.5 / 1.2276, burstDamage / tickDamage);
    }

    [Fact]
    public void Corrosive_Spill_Has_A_3_Percent_Chance_Per_Combo_Point_Spent()
    {
        var f = StepFights.Mara(talents: [CorrosiveSpill.TalentId]).WithoutDamageSpread();
        var procs = f.ForceProcs(key => key == CorrosiveSpill.ProcKey ? true : null);
        f.Set(Mara.ComboPoints, 4);

        f.Cast<QueensFang>();

        f.Wait(5);

        var chances = procs.ChancesOf(CorrosiveSpill.ProcKey);
        var ticks = f.Ticks(CorrosiveSpill.DamageEffectId);
        using var check = new Checks(f);
        check.Equal(4, chances.Count, what: "Corrosive Spill rolls");
        foreach (double chance in chances)
            check.Equal(0.03, chance, what: "a Corrosive Spill roll's chance");
        check.True(ticks.Count > 0, what: "spill ticks");
    }

    [Fact]
    public void Hemotoxin_Has_A_12_Percent_Chance_To_Apply_A_Stack()
    {
        var f = StepFights.Mara(talents: [Hemotoxin.TalentId]).WithoutDamageSpread();
        var procs = f.ForceProcs(key => key == Hemotoxin.ProcKey ? true : null);

        f.Cast<Backstab>();
        f.Wait(4);

        var ticks = f.Ticks(Hemotoxin.PoisonEffectId);
        using var check = new Checks(f);
        check.Equal(0.12, procs.ChancesOf(Hemotoxin.ProcKey).First());
        check.True(ticks.Count >= 2);
        check.Seconds(1.5, (ticks[1].Time - ticks[0].Time).TotalSeconds);
    }

    private static StepDriver BurstFight(int others = 0, int points = 1, bool seethingPoison = false, double haste = 0)
    {
        var f = StepFights.Mara(haste: haste, enemies: 1 + others, talents: [Hemotoxin.TalentId]).WithoutDamageSpread();
        int rolls = 0;
        f.ForceProcs(key => key == Hemotoxin.ProcKey ? rolls++ == 0 : null);

        if (seethingPoison)
        {
            f.Cast<BroodingShadows>();
            f.Cast<WidowsBite>();
        }
        else f.Cast<Backstab>();
        f.Set(Mara.ComboPoints, points);
        f.Cast<HemorrhagingStrike>();
        f.Wait(35);
        return f;
    }

    private static double BleedTotal(StepDriver f) =>
        f.Damage("Hemorrhage").Where(hit => hit.Target == f.Enemy.Name).Sum(hit => hit.Value);

    [Fact]
    public void Hemotoxins_Burst_Deals_75_Percent_Of_The_Bleed_To_The_Target()
    {
        var f = BurstFight();

        var bursts = f.Ticks(Hemotoxin.BurstEffectId);

        using var check = new Checks(f);
        check.Equal(1, bursts.Count);
        check.Ratio(0.75, bursts[0].Value / BleedTotal(f));
    }

    [Fact]
    public void Hemotoxins_Burst_Consumes_The_Stack()
    {
        var f = StepFights.Mara(talents: [Hemotoxin.TalentId]).WithoutDamageSpread();
        int rolls = 0;
        f.ForceProcs(key => key == Hemotoxin.ProcKey ? rolls++ == 0 : null);

        f.Cast<Backstab>();
        f.Set(Mara.ComboPoints, 1);
        f.Cast<HemorrhagingStrike>();
        f.Set(Mara.ComboPoints, 1);
        f.Cast<HemorrhagingStrike>();

        Assert.Equal(1, f.Ticks(Hemotoxin.BurstEffectId).Count);
    }

    [Fact]
    public void Hemorrhaging_Strike_Without_A_Stack_Has_No_Burst()
    {
        var f = StepFights.Mara(enemies: 2, talents: [Hemotoxin.TalentId]);
        f.ForceProcs(key => key == Hemotoxin.ProcKey ? false : null);

        f.Set(Mara.ComboPoints, 1);
        f.Cast<HemorrhagingStrike>();

        Assert.Empty(f.Ticks(Hemotoxin.BurstEffectId));
    }

    [Fact]
    public void Hemotoxins_Burst_Deals_50_Percent_Of_The_Bleed_To_A_Nearby_Enemy()
    {
        var f = BurstFight(others: 1);

        var bursts = f.Ticks(Hemotoxin.BurstEffectId);
        var nearby = bursts.Single(hit => hit.Target != f.Enemy.Name);

        AssertRatio(0.50, nearby.Value / BleedTotal(f));
    }

    [Fact]
    public void Hemotoxins_Burst_Hits_Every_Enemy_Once()
    {
        var f = BurstFight(others: 3);

        var bursts = f.Ticks(Hemotoxin.BurstEffectId);

        using var check = new Checks(f);
        check.Equal(4, bursts.Count);
        check.Equal(4, bursts.Select(hit => hit.Target).Distinct().Count());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void Hemotoxins_Burst_On_Nearby_Enemies_Falls_Off_With_Their_Number(int others)
    {
        var loneFight = BurstFight(others: 1);
        double lone = loneFight.Ticks(Hemotoxin.BurstEffectId).Single(hit => hit.Target != loneFight.Enemy.Name).Value;
        var f = BurstFight(others);
        var bursts = f.Ticks(Hemotoxin.BurstEffectId);

        using var check = new Checks(f);
        foreach (var nearby in bursts.Where(hit => hit.Target != f.Enemy.Name))
            check.Ratio(1 / Math.Sqrt(others), nearby.Value / lone);
        check.Ratio(1.0, bursts.Single(hit => hit.Target == f.Enemy.Name).Value / (BleedTotal(f) * 0.75));
    }

    [Fact]
    public void Hemotoxins_Burst_Grows_With_The_Combo_Points_Spent()
    {
        double at1 = BurstFight(points: 1).Ticks(Hemotoxin.BurstEffectId).Single().Value;
        double at6 = BurstFight(points: 6).Ticks(Hemotoxin.BurstEffectId).Single().Value;

        AssertRatio(2.0, at6 / at1);
    }

    [Fact]
    public void Hemotoxins_Burst_Carries_The_Bleeds_Seething_Poison_Bonus()
    {
        double plain = BurstFight().Ticks(Hemotoxin.BurstEffectId).Single().Value;
        double poisoned = BurstFight(seethingPoison: true).Ticks(Hemotoxin.BurstEffectId).Single().Value;

        AssertRatio(1.2, poisoned / plain);
    }

    [Theory]
    [InlineData(0.2)]
    [InlineData(0.4)]
    [InlineData(0.6)]
    public void Hemotoxins_Damage_Double_Dips_On_Haste(double haste)
    {
        double baseBurst = BurstFight().Ticks(Hemotoxin.BurstEffectId).Single().Value;
        double expectedBurst = baseBurst * (1 + haste) * (1 + 0.5 * haste);

        double actualBurst = BurstFight(haste: haste).Ticks(Hemotoxin.BurstEffectId).Single().Value;

        AssertRatio(expectedBurst, actualBurst);
    }
}
