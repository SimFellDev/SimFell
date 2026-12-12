using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Tests.Functional;

public class MaraTalents
{
    private static double PlainQueensFang()
    {
        var fight = StepFights.Mara().WithoutDamageSpread();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();
        return fight.Damage<QueensFang>().First().Value;
    }

    private static double PlainArachnidAssault()
    {
        var fight = StepFights.Mara().WithoutDamageSpread();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<ArachnidAssault>();
        return fight.Damage<ArachnidAssault>().First().Value;
    }

    [Fact]
    public void Assassins_Guile_Raises_Finisher_Damage_By_40_Percent_For_5_Seconds()
    {
        var plainDamage = PlainQueensFang();
        var fight = StepFights.Mara(talents: [AssassinsGuile.TalentId]).WithoutDamageSpread();

        fight.Cast<BroodingShadows>();
        fight.Cast<StealthSkitteringBlades>();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();
        fight.Wait(6);
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();

        var hits = fight.Damage<QueensFang>();
        using var check = new Checks(fight);
        check.Ratio(1.4, hits[0].Value / plainDamage);
        check.Ratio(1.0, hits[1].Value / plainDamage);
    }

    [Fact]
    public void Feed_The_Queen_Raises_The_Next_Queens_Fang_By_12_Percent_Per_Stack()
    {
        var plainDamage = PlainQueensFang();
        var fight = StepFights.Mara(enemies: 3, talents: [FeedTheQueen.TalentId]).WithoutDamageSpread();

        fight.Cast<SkitteringBlades>();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();

        var hits = fight.Damage<QueensFang>();
        using var check = new Checks(fight);
        check.Ratio(1.36, hits[0].Value / plainDamage);
        check.Ratio(1.0, hits[1].Value / plainDamage);
    }

    [Fact]
    public void Malevolence_Doubles_The_Other_Finisher_After_Each_Finisher()
    {
        var plainFangDamage = PlainQueensFang();
        var plainAssaultDamage = PlainArachnidAssault();
        var fight = StepFights.Mara(talents: [Malevolence.TalentId]).WithoutDamageSpread();

        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<ArachnidAssault>();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();

        using var check = new Checks(fight);
        check.Ratio(1.0, fight.Damage<QueensFang>()[0].Value / plainFangDamage);
        check.Ratio(2.0, fight.Damage<ArachnidAssault>()[0].Value / plainAssaultDamage);
        check.Ratio(2.0, fight.Damage<QueensFang>()[1].Value / plainFangDamage);
    }

    [Fact]
    public void Deadly_Scheme_Gives_The_Next_Finisher_100_Percent_Crit_After_200_Energy_Spent()
    {
        var fight = StepFights.Mara(talents: [DeadlyScheme.TalentId]);

        for (var backstab = 0; backstab < 10; backstab++) fight.Cast<Backstab>();
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<QueensFang>();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();

        var hits = fight.Damage<QueensFang>();
        using var check = new Checks(fight);
        check.Equal(1.0, hits[0].CritChance, 1e-9);
        check.Equal(0.0, hits[1].CritChance, 1e-9);
    }

    [Fact]
    public void Deadly_Scheme_Needs_40_Stacks()
    {
        var fight = StepFights.Mara(talents: [DeadlyScheme.TalentId]);

        for (var backstab = 0; backstab < 9; backstab++) fight.Cast<Backstab>();
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<QueensFang>();

        Assert.Equal(0.0, fight.Damage<QueensFang>()[0].CritChance, 1e-9);
    }

    [Fact]
    public void Arachnid_Onslaught_Raises_Arachnid_Assault_By_20_Percent_Against_A_Bleeding_Enemy()
    {
        var plainDamage = PlainArachnidAssault();
        var fight = StepFights.Mara(talents: [ArachnidOnslaught.TalentId]).WithoutDamageSpread();
        fight.Set(Mara.ComboPoints, 1);

        fight.Cast<HemorrhagingStrike>();
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<ArachnidAssault>();

        AssertRatio(1.2, fight.Damage<ArachnidAssault>().First().Value / plainDamage);
    }

    [Fact]
    public void Maidens_Doom_Raises_Maiden_Of_Deaths_Bonus_To_40_Percent_On_Low_Enemies()
    {
        var fight = StepFights.Mara(enemies: 2, talents: [MaidensDoom.TalentId]).WithoutDamageSpread();
        var weak = fight.Enemies()[1];
        fight.SetHealth(0.2, on: weak);

        fight.Cast<MaidenOfDeath>();

        fight.Cast<SkitteringBlades>();

        var hits = fight.Damage<SkitteringBlades>();
        var healthyDamage = hits.First(hit => hit.Target == fight.Enemy.Name).Value;
        var lowDamage = hits.First(hit => hit.Target == weak.Name).Value;
        AssertRatio(1.4 / 1.2, lowDamage / healthyDamage);
    }

    [Fact]
    public void Puncture_Gives_Widows_Bite_100_Percent_Crit_Chance()
    {
        var fight = StepFights.Mara(talents: [Puncture.TalentId]);

        fight.Cast<WidowsBite>();

        Assert.All(fight.Damage<WidowsBite>(), hit => Assert.Equal(1.0, hit.CritChance, 1e-9));
    }

    [Theory]
    [InlineData(1, 0.05)]
    [InlineData(3, 0.07)]
    [InlineData(7, 0.10)]
    public void Red_Ledger_Gives_5_Percent_Crit_Plus_1_Per_Further_Bleeding_Enemy_Up_To_10(int bleeding, double crit)
    {
        var fight = StepFights.Mara(enemies: bleeding, talents: [RedLedger.TalentId]);

        foreach (var enemy in fight.Enemies())
        {
            fight.Set(Mara.Energy, 200);
            fight.Set(Mara.ComboPoints, 1);
            fight.Cast<HemorrhagingStrike>(enemy);
            fight.Wait(1.1);
        }

        fight.Cast<SkitteringBlades>();

        Assert.Equal(crit, fight.Damage<SkitteringBlades>().Last().CritChance, 1e-9);
    }

    [Fact]
    public void Bloodrush_Makes_The_Bleed_Tick_20_Percent_Faster()
    {
        var fight = StepFights.Mara(talents: [Bloodrush.TalentId]);
        fight.Set(Mara.ComboPoints, 1);

        fight.Cast<HemorrhagingStrike>();

        fight.Wait(8);

        var ticks = fight.Damage("Hemorrhage");
        using var check = new Checks(fight);
        check.True(ticks.Count >= 3);
        check.Seconds(2.5, (ticks[1].Time - ticks[0].Time).TotalSeconds);
    }

    [Fact]
    public void Gushing_Blood_Spreads_The_Bleed_To_4_More_Enemies_During_Maiden_Of_Death()
    {
        var fight = StepFights.Mara(enemies: 7, talents: [GushingBlood.TalentId]);

        fight.Cast<MaidenOfDeath>();
        fight.Set(Mara.ComboPoints, 1);

        fight.Cast<HemorrhagingStrike>();

        Assert.Equal(5, fight.MaraOf().Hemorrhage.ActiveCount(fight.Context));
    }

    [Fact]
    public void Gushing_Blood_Copies_Last_As_Long_As_The_Struck_Enemys_Bleed()
    {
        var fight = StepFights.Mara(enemies: 3, talents: [GushingBlood.TalentId]);
        var others = fight.Enemies().Where(enemy => enemy != fight.Enemy).ToList();

        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>();
        var firstEnd = fight.CompletedAt("Hemorrhaging Strike") + 15;
        fight.Cast<MaidenOfDeath>();
        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>();
        var struck = fight.CompletedAt("Hemorrhaging Strike");
        var end = struck + 15 + Math.Min(firstEnd - struck, 0.3 * 15);

        fight.WaitUntil(end - 0.1);

        using var check = new Checks(fight);
        check.True(fight.HasDebuff("Hemorrhage", on: fight.Enemy));
        foreach (var enemy in others) check.True(fight.HasDebuff("Hemorrhage", on: enemy), what: "a copy before the struck enemy's bleed ends");

        fight.WaitUntil(end + 0.1);

        check.False(fight.HasDebuff("Hemorrhage", on: fight.Enemy));
        foreach (var enemy in others) check.False(fight.HasDebuff("Hemorrhage", on: enemy), what: "a copy after the struck enemy's bleed ends");
    }

    [Fact]
    public void Gushing_Blood_Keeps_The_30_Percent_Carry_Over_On_Every_Bleeding_Enemy()
    {
        var fight = StepFights.Mara(enemies: 2, talents: [GushingBlood.TalentId]);
        var struck = fight.Enemies()[0];
        var other = fight.Enemies()[1];

        fight.Set(Mara.ComboPoints, 6);
        fight.Cast<HemorrhagingStrike>(struck);
        fight.Set(Mara.ComboPoints, 6);
        fight.Cast<HemorrhagingStrike>(other);
        fight.Cast<MaidenOfDeath>();
        fight.Set(Mara.ComboPoints, 6);
        fight.Cast<HemorrhagingStrike>(struck);
        var end = fight.CompletedAt("Hemorrhaging Strike") + 39;

        fight.WaitUntil(end - 0.1);

        using var check = new Checks(fight);
        check.True(fight.HasDebuff("Hemorrhage", on: struck));
        check.True(fight.HasDebuff("Hemorrhage", on: other));

        fight.WaitUntil(end + 0.1);

        check.False(fight.HasDebuff("Hemorrhage", on: struck));
        check.False(fight.HasDebuff("Hemorrhage", on: other));
    }

    [Fact]
    public void Gushing_Blood_Restarts_The_Bleeds_Ticks_On_Each_Strike_During_Maiden_Of_Death()
    {
        var fight = StepFights.Mara(talents: [GushingBlood.TalentId]);

        fight.Cast<MaidenOfDeath>();
        while (fight.Has(MaidenOfDeath.Buff))
        {
            fight.FillResources();
            fight.Cast<HemorrhagingStrike>();
        }
        var last = fight.CompletedAt("Hemorrhaging Strike");
        fight.Wait(3.5);

        var ticks = fight.Damage("Hemorrhage");
        using var check = new Checks(fight);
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
        var plainBleedDamage = plainScenario.Damage("Hemorrhage").First().Value;

        var gushingScenario = StepFights.Mara(talents: [GushingBlood.TalentId]).WithoutDamageSpread();

        gushingScenario.Cast<BroodingShadows>();
        gushingScenario.Cast<WidowsBite>();
        gushingScenario.Set(Mara.ComboPoints, 1);
        gushingScenario.Cast<HemorrhagingStrike>();
        gushingScenario.Wait(4);
        var gushingBleedDamage = gushingScenario.Damage("Hemorrhage").First().Value;

        AssertRatio(1.8, gushingBleedDamage / plainBleedDamage);
    }

    [Fact]
    public void Caustic_Wounds_Has_A_30_Percent_Chance_On_A_Bleeding_Enemy()
    {
        var fight = StepFights.Mara(talents: [CausticWounds.TalentId]);
        var procs = fight.ForceProcs(key => key == CausticWounds.ProcKey ? true : null);

        fight.Cast<Backstab>();

        Assert.Empty(procs.ChancesOf(CausticWounds.ProcKey));

        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>();

        fight.Cast<Backstab>();

        using var check = new Checks(fight);
        check.Equal(0.3, procs.ChancesOf(CausticWounds.ProcKey).Single());
        check.Equal(1, fight.Damage("Caustic Poison").Count);
    }

    [Fact]
    public void Seething_Burst_Has_A_20_Percent_Chance_To_Erupt_For_150_Percent()
    {
        var fight = StepFights.Mara(talents: [SeethingBurst.TalentId]).WithoutDamageSpread();
        var procs = fight.ForceProcs(key => key == SeethingBurst.ProcKey ? true : null);

        fight.Cast<BroodingShadows>();
        fight.Cast<WidowsBite>();

        fight.Wait(2.5);

        var tickDamage = fight.Damage("Seething Poison").First().Value;
        var burstDamage = fight.Damage("Seething Burst").First().Value;
        using var check = new Checks(fight);
        foreach (var chance in procs.ChancesOf(SeethingBurst.ProcKey))
            check.Equal(0.2, chance, what: "a Seething Burst roll's chance");
        check.Ratio(1.5 / 1.2276, burstDamage / tickDamage);
    }

    [Fact]
    public void Corrosive_Spill_Has_A_3_Percent_Chance_Per_Combo_Point_Spent()
    {
        var fight = StepFights.Mara(talents: [CorrosiveSpill.TalentId]).WithoutDamageSpread();
        var procs = fight.ForceProcs(key => key == CorrosiveSpill.ProcKey ? true : null);
        fight.Set(Mara.ComboPoints, 4);

        fight.Cast<QueensFang>();

        fight.Wait(5);

        var chances = procs.ChancesOf(CorrosiveSpill.ProcKey);
        var ticks = fight.Ticks(CorrosiveSpill.DamageEffectId);
        using var check = new Checks(fight);
        check.Equal(4, chances.Count, what: "Corrosive Spill rolls");
        foreach (var chance in chances)
            check.Equal(0.03, chance, what: "a Corrosive Spill roll's chance");
        check.True(ticks.Count > 0, what: "spill ticks");
    }

    [Fact]
    public void Hemotoxin_Has_A_12_Percent_Chance_To_Apply_A_Stack()
    {
        var fight = StepFights.Mara(talents: [Hemotoxin.TalentId]).WithoutDamageSpread();
        var procs = fight.ForceProcs(key => key == Hemotoxin.ProcKey ? true : null);

        fight.Cast<Backstab>();
        fight.Wait(4);

        var ticks = fight.Ticks(Hemotoxin.PoisonEffectId);
        using var check = new Checks(fight);
        check.Equal(0.12, procs.ChancesOf(Hemotoxin.ProcKey).First());
        check.True(ticks.Count >= 2);
        check.Seconds(1.5, (ticks[1].Time - ticks[0].Time).TotalSeconds);
    }

    private static StepDriver BurstFight(int others = 0, int points = 1, bool seethingPoison = false, double haste = 0)
    {
        var fight = StepFights.Mara(haste: haste, enemies: 1 + others, talents: [Hemotoxin.TalentId]).WithoutDamageSpread();
        var rolls = 0;
        fight.ForceProcs(key => key == Hemotoxin.ProcKey ? rolls++ == 0 : null);

        if (seethingPoison)
        {
            fight.Cast<BroodingShadows>();
            fight.Cast<WidowsBite>();
        }
        else fight.Cast<Backstab>();
        fight.Set(Mara.ComboPoints, points);
        fight.Cast<HemorrhagingStrike>();
        fight.Wait(35);
        return fight;
    }

    private static double BleedTotal(StepDriver fight) =>
        fight.Damage("Hemorrhage").Where(hit => hit.Target == fight.Enemy.Name).Sum(hit => hit.Value);

    [Fact]
    public void Hemotoxins_Burst_Deals_75_Percent_Of_The_Bleed_To_The_Target()
    {
        var fight = BurstFight();

        var bursts = fight.Ticks(Hemotoxin.BurstEffectId);

        using var check = new Checks(fight);
        check.Equal(1, bursts.Count);
        check.Ratio(0.75, bursts[0].Value / BleedTotal(fight));
    }

    [Fact]
    public void Hemotoxins_Burst_Consumes_The_Stack()
    {
        var fight = StepFights.Mara(talents: [Hemotoxin.TalentId]).WithoutDamageSpread();
        var rolls = 0;
        fight.ForceProcs(key => key == Hemotoxin.ProcKey ? rolls++ == 0 : null);

        fight.Cast<Backstab>();
        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>();
        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>();

        Assert.Equal(1, fight.Ticks(Hemotoxin.BurstEffectId).Count);
    }

    [Fact]
    public void Hemorrhaging_Strike_Without_A_Stack_Has_No_Burst()
    {
        var fight = StepFights.Mara(enemies: 2, talents: [Hemotoxin.TalentId]);
        fight.ForceProcs(key => key == Hemotoxin.ProcKey ? false : null);

        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>();

        Assert.Empty(fight.Ticks(Hemotoxin.BurstEffectId));
    }

    [Fact]
    public void Hemotoxins_Burst_Deals_50_Percent_Of_The_Bleed_To_A_Nearby_Enemy()
    {
        var fight = BurstFight(others: 1);

        var bursts = fight.Ticks(Hemotoxin.BurstEffectId);
        var nearby = bursts.Single(hit => hit.Target != fight.Enemy.Name);

        AssertRatio(0.50, nearby.Value / BleedTotal(fight));
    }

    [Fact]
    public void Hemotoxins_Burst_Hits_Every_Enemy_Once()
    {
        var fight = BurstFight(others: 3);

        var bursts = fight.Ticks(Hemotoxin.BurstEffectId);

        using var check = new Checks(fight);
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
        var lone = loneFight.Ticks(Hemotoxin.BurstEffectId).Single(hit => hit.Target != loneFight.Enemy.Name).Value;
        var fight = BurstFight(others);
        var bursts = fight.Ticks(Hemotoxin.BurstEffectId);

        using var check = new Checks(fight);
        foreach (var nearby in bursts.Where(hit => hit.Target != fight.Enemy.Name))
            check.Ratio(1 / Math.Sqrt(others), nearby.Value / lone);
        check.Ratio(1.0, bursts.Single(hit => hit.Target == fight.Enemy.Name).Value / (BleedTotal(fight) * 0.75));
    }

    [Fact]
    public void Hemotoxins_Burst_Grows_With_The_Combo_Points_Spent()
    {
        var atOnePoint = BurstFight(points: 1).Ticks(Hemotoxin.BurstEffectId).Single().Value;
        var atSixPoints = BurstFight(points: 6).Ticks(Hemotoxin.BurstEffectId).Single().Value;

        AssertRatio(2.0, atSixPoints / atOnePoint);
    }

    [Fact]
    public void Hemotoxins_Burst_Carries_The_Bleeds_Seething_Poison_Bonus()
    {
        var plain = BurstFight().Ticks(Hemotoxin.BurstEffectId).Single().Value;
        var poisoned = BurstFight(seethingPoison: true).Ticks(Hemotoxin.BurstEffectId).Single().Value;

        AssertRatio(1.2, poisoned / plain);
    }

    [Theory]
    [InlineData(0.2)]
    [InlineData(0.4)]
    [InlineData(0.6)]
    public void Hemotoxins_Damage_Double_Dips_On_Haste(double haste)
    {
        var baseBurst = BurstFight().Ticks(Hemotoxin.BurstEffectId).Single().Value;
        var expectedBurst = baseBurst * (1 + haste) * (1 + 0.5 * haste);

        var actualBurst = BurstFight(haste: haste).Ticks(Hemotoxin.BurstEffectId).Single().Value;

        AssertRatio(expectedBurst, actualBurst);
    }
}
