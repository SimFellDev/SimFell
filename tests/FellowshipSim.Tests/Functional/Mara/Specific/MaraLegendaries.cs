using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Tests.Functional;

public class MaraLegendaries
{
    private readonly record struct BurstDamage(double Target, double Nearby);

    private readonly record struct VenomResult(double TickOverCrit, bool ClonesCrit);

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    [InlineData(0.3)]
    public void From_The_Shadows_Makes_The_Bleeds_Tick_Period_87_Percent(double haste)
    {
        var tick = 3 * 0.87 / (1 + haste);
        var fight = StepFights.Mara(haste: haste, legendaries: [FromTheShadows.HeadItemId]);
        fight.ForceProcs(key => key == FromTheShadows.ProcKey ? false : null);
        fight.Set(Mara.ComboPoints, 1);

        fight.Cast<HemorrhagingStrike>();
        fight.Wait(20);
        var ticks = fight.Damage("Hemorrhage");

        using var check = new Checks(fight);
        check.Equal(FullTicks(15, tick) + PartialTick(15, tick, 0.1), ticks.Count);
        check.Seconds(tick, ticks[1].Time.TotalSeconds - ticks[0].Time.TotalSeconds);
    }

    [Fact]
    public void From_The_Shadows_Has_A_15_Percent_Chance_On_Each_Hit_On_A_Bleeding_Enemy()
    {
        var fight = StepFights.Mara(legendaries: [FromTheShadows.HeadItemId]);
        var procs = fight.ForceProcs(key => key == FromTheShadows.ProcKey ? false : null);

        fight.Cast<Backstab>();
        var rollsBeforeTheBleed = procs.ChancesOf(FromTheShadows.ProcKey).Count;
        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>();
        var bleedStart = fight.Damage<HemorrhagingStrike>().Single().Time;
        fight.Wait(6);
        var hitsOnTheBleedingEnemy = fight.DamageBetween(after: bleedStart);
        var chances = procs.ChancesOf(FromTheShadows.ProcKey);

        using var check = new Checks(fight);
        check.Equal(0, rollsBeforeTheBleed);
        check.True(hitsOnTheBleedingEnemy.Count > 0);
        check.Equal(hitsOnTheBleedingEnemy.Count, chances.Count);
        check.True(chances.All(chance => chance == 0.15));
    }

    [Fact]
    public void From_The_Shadows_Clone_Strikes_A_Queens_Fang_At_6_Combo_Points()
    {
        var plainScenario = StepFights.Mara(legendaries: [FromTheShadows.HeadItemId]).WithoutDamageSpread();
        plainScenario.ForceProcs(key => key == FromTheShadows.ProcKey ? false : null);
        plainScenario.Set(Mara.ComboPoints, 1);

        plainScenario.Cast<HemorrhagingStrike>();
        plainScenario.Set(Mara.ComboPoints, 6);
        plainScenario.Cast<QueensFang>();
        var ownQueensFangDamage = plainScenario.Damage<QueensFang>().Single().Value;

        var cloneScenario = StepFights.Mara(legendaries: [FromTheShadows.HeadItemId]).WithoutDamageSpread();
        var summoned = false;
        cloneScenario.ForceProcs(key => key == FromTheShadows.ProcKey ? !summoned && (summoned = true) : null);
        cloneScenario.Set(Mara.ComboPoints, 1);

        cloneScenario.Cast<HemorrhagingStrike>();
        cloneScenario.Wait(4);
        var cloneHits = cloneScenario.Damage("Queen's Fang (shadowy clone)");

        using var check = new Checks(cloneScenario);
        check.Equal(1, cloneHits.Count);
        check.Ratio(1.0, cloneHits[0].Value / ownQueensFangDamage);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Bloodrush_And_From_The_Shadows_Multiply_The_Bleeds_Tick_Period(double haste)
    {
        var tick = 3 * 0.87 / 1.2 / (1 + haste);
        var fight = StepFights.Mara(haste: haste, talents: [Bloodrush.TalentId], legendaries: [FromTheShadows.HeadItemId]);
        fight.ForceProcs(key => key == FromTheShadows.ProcKey ? false : null);
        fight.Set(Mara.ComboPoints, 1);

        fight.Cast<HemorrhagingStrike>();
        fight.Wait(20);

        var ticks = fight.Damage("Hemorrhage");
        using var check = new Checks(fight);
        check.Equal(FullTicks(15, tick) + PartialTick(15, tick, 0.1), ticks.Count);
        check.Seconds(tick, ticks[1].Time.TotalSeconds - ticks[0].Time.TotalSeconds);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Gushing_Blood_Copies_Take_From_The_Shadows_Twice(double haste)
    {
        var tick = 3 * 0.87 * 0.87 / 1.2 / (1 + haste);
        var fight = StepFights.Mara(haste: haste, enemies: 2,
            talents: [GushingBlood.TalentId, Bloodrush.TalentId], legendaries: [FromTheShadows.HeadItemId]);
        fight.ForceProcs(key => key == FromTheShadows.ProcKey ? false : null);
        var struck = fight.Enemies()[0];
        var other = fight.Enemies()[1];

        fight.Cast<MaidenOfDeath>();
        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>(struck);
        var strike = fight.CompletedAt("Hemorrhaging Strike");
        fight.Wait(5);

        using var check = new Checks(fight);
        foreach (var enemy in new[] { struck, other })
        {
            var ticks = fight.Damage("Hemorrhage").Where(hit => hit.Target == enemy.Name).ToList();
            check.True(ticks.Count >= 2, what: $"two ticks on {enemy.Name}");
            check.Seconds(strike + tick, ticks[0].Time.TotalSeconds, what: $"first tick on {enemy.Name}");
            check.Seconds(tick, ticks[1].Time.TotalSeconds - ticks[0].Time.TotalSeconds, what: $"tick period on {enemy.Name}");
        }
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.2, true)]
    [InlineData(0.0, false)]
    [InlineData(0.2, false)]
    public void From_The_Shadows_Applies_Twice_To_The_Bleed_Gushing_Blood_Copies(double haste, bool gushingBlood)
    {
        var fight = StepFights.Mara(haste: haste, enemies: 2, talents: gushingBlood ? [GushingBlood.TalentId] : null,
            legendaries: [FromTheShadows.HeadItemId]);
        fight.ForceProcs(key => key == FromTheShadows.ProcKey ? false : null);
        var struck = fight.Enemies()[0];
        var other = fight.Enemies()[1];

        fight.Cast<MaidenOfDeath>();
        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>(struck);
        fight.Wait(5);

        List<StepEvent> Ticks(EnemyTarget enemy) => fight.Damage("Hemorrhage").Where(hit => hit.Target == enemy.Name).ToList();
        double Period(EnemyTarget enemy) => (Ticks(enemy)[1].Time - Ticks(enemy)[0].Time).TotalSeconds;

        using var check = new Checks(fight);
        var fromTheShadows = gushingBlood ? 0.87 * 0.87 : 0.87;
        check.Seconds(3 * fromTheShadows / (1 + haste), Period(struck), what: "the struck enemy's tick period");
        if (gushingBlood) check.Seconds(3 * fromTheShadows / (1 + haste), Period(other), what: "the copy's tick period");
        else check.Equal(0, Ticks(other).Count, what: "ticks on the other enemy");
    }

    private static BurstDamage HemotoxinBurst(bool gushingBlood, bool fromTheShadows, bool maiden)
    {
        int[] talents = gushingBlood ? [Hemotoxin.TalentId, GushingBlood.TalentId] : [Hemotoxin.TalentId];
        var fight = StepFights.Mara(enemies: 2, talents: talents,
            legendaries: [fromTheShadows ? FromTheShadows.HeadItemId : VexirasVenom.LegsItemId]).WithoutDamageSpread();
        var hemotoxinRolls = 0;
        fight.ForceProcs(key => key == FromTheShadows.ProcKey ? false : key == Hemotoxin.ProcKey ? hemotoxinRolls++ == 0 : null);

        if (maiden) fight.Cast<MaidenOfDeath>();
        fight.Cast<Backstab>(fight.Enemy);
        fight.Set(Mara.ComboPoints, 1);
        fight.Cast<HemorrhagingStrike>(fight.Enemy);

        var bursts = fight.Ticks(Hemotoxin.BurstEffectId);
        Assert.Equal(2, bursts.Count);
        return new BurstDamage(bursts.Single(hit => hit.Target == fight.Enemy.Name).Value, bursts.Single(hit => hit.Target != fight.Enemy.Name).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hemotoxins_Burst_Takes_From_The_Shadows_Once_And_Maiden_Of_Death_Once(bool gushingBlood)
    {
        var withFts = HemotoxinBurst(gushingBlood, fromTheShadows: true, maiden: true);
        var withoutFts = HemotoxinBurst(gushingBlood, fromTheShadows: false, maiden: true);
        var withoutMaiden = HemotoxinBurst(gushingBlood, fromTheShadows: true, maiden: false);
        var withoutGushingBlood = HemotoxinBurst(gushingBlood: false, fromTheShadows: true, maiden: true);

        using var check = new Checks();
        check.Ratio(1 / 0.87, withFts.Target / withoutFts.Target, what: "From the Shadows on the target's burst");
        check.Ratio(1 / 0.87, withFts.Nearby / withoutFts.Nearby, what: "From the Shadows on the other enemy's burst");
        check.Ratio(1.2, withFts.Target / withoutMaiden.Target, what: "Maiden of Death on the target's burst");
        check.Ratio(1.2, withFts.Nearby / withoutMaiden.Nearby, what: "Maiden of Death on the other enemy's burst");
        check.Ratio(1.0, withFts.Target / withoutGushingBlood.Target, what: "Gushing Blood on the target's burst");
        check.Ratio(1.0, withFts.Nearby / withoutGushingBlood.Nearby, what: "Gushing Blood on the other enemy's burst");
    }

    [Theory]
    [InlineData("Queen's Fang", true, true)]
    [InlineData("Queen's Fang", false, false)]
    [InlineData("Arachnid Assault", true, true)]
    [InlineData("Arachnid Assault", false, false)]
    [InlineData("Hemorrhaging Strike", true, false)]
    [InlineData("Backstab", true, false)]
    public void Vexiras_Venom_Comes_From_Queens_Fang_And_Arachnid_Assault_Crits(string ability, bool crit, bool venom)
    {
        var fight = StepFights.Mara(legendaries: [VexirasVenom.LegsItemId]);
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast(ability, crit: crit);

        Assert.Equal(venom, fight.HasDebuff("Vexira's Venom", on: fight.Enemy));
    }

    [Theory]
    [InlineData("Queen's Fang")]
    [InlineData("Arachnid Assault")]
    public void Vexiras_Venom_Ticks_Deal_28_Percent_Of_The_Crit_Over_3(string ability)
    {
        var fight = StepFights.Mara(legendaries: [VexirasVenom.LegsItemId]).WithoutDamageSpread();
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast(ability, crit: true);
        fight.Wait(3);
        var critDamage = fight.Damage(ability).Single().Value;
        var ticks = fight.Ticks(VexirasVenom.EffectId);

        AssertRatio(0.28 / 3, ticks[0].Value / critDamage);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(0.2)]
    [InlineData(0.3)]
    public void Vexiras_Venom_Ticks_Every_Hasted_2_Seconds_For_6_Seconds_With_A_Partial(double haste)
    {
        var tick = 2 / (1 + haste);
        var fight = StepFights.Mara(haste: haste, legendaries: [VexirasVenom.LegsItemId]).WithoutDamageSpread();
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<QueensFang>(crit: true);
        fight.Wait(8);
        var critTime = fight.Damage<QueensFang>().Single().Time.TotalSeconds;
        var ticks = fight.Ticks(VexirasVenom.EffectId);

        using var check = new Checks(fight);
        check.Equal(FullTicks(6, tick) + PartialTick(6, tick, 0.1), ticks.Count);
        check.Equal(6 * (1 + haste) / 2, ticks.Sum(t => t.Value) / ticks[0].Value, 0.03);
        check.Seconds(critTime + tick, ticks[0].Time.TotalSeconds);
    }

    [Fact]
    public void Vexiras_Venom_Lasts_6_Seconds()
    {
        var fight = StepFights.Mara(legendaries: [VexirasVenom.LegsItemId]);
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<QueensFang>(crit: true);
        var end = fight.Damage<QueensFang>().Single().Time.TotalSeconds + 6.0;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.HasDebuff("Vexira's Venom", on: fight.Enemy));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.HasDebuff("Vexira's Venom", on: fight.Enemy));
    }

    [Fact]
    public void Vexiras_Venom_Restarts_Its_6_Seconds_On_A_New_Crit()
    {
        var fight = StepFights.Mara(legendaries: [VexirasVenom.LegsItemId]);
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<QueensFang>(crit: true);
        fight.WaitUntil(fight.Damage<QueensFang>().Single().Time.TotalSeconds + 3.0);
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>(crit: true);
        var end = fight.Damage<QueensFang>().Last().Time.TotalSeconds + 6.0;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.HasDebuff("Vexira's Venom", on: fight.Enemy));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.HasDebuff("Vexira's Venom", on: fight.Enemy));
    }

    [Fact]
    public void Vexiras_Venom_Keeps_Its_Tick_Timing_On_A_New_Crit()
    {
        var fight = StepFights.Mara(legendaries: [VexirasVenom.LegsItemId]);
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<QueensFang>(crit: true);
        var firstCrit = fight.Damage<QueensFang>().Single().Time.TotalSeconds;
        fight.WaitUntil(firstCrit + 2.5);
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>(crit: true);
        var secondCrit = fight.Damage<QueensFang>().Last().Time.TotalSeconds;
        fight.Wait(3);
        var nextTick = fight.Ticks(VexirasVenom.EffectId).First(t => t.Time.TotalSeconds > secondCrit);

        AssertSeconds(firstCrit + 4.0, nextTick.Time.TotalSeconds);
    }

    [Fact]
    public void Vexiras_Venom_Gets_Nothing_From_The_Shadowy_Clones_Crits()
    {
        VenomResult Venom(double crit)
        {
            var fight = StepFights.Mara(crit: crit, legendaries: [VexirasVenom.LegsItemId]).WithoutDamageSpread();
            fight.Set(Hero.SpiritPoints, 100);

            fight.Cast<MatriarchMacabre>();
            fight.Set(Mara.ComboPoints, 3);
            fight.Cast<QueensFang>(crit: true);
            fight.Wait(3);
            var critDamage = fight.Damage<QueensFang>().Single().Value;
            var clones = fight.Damage("Queen's Fang (shadowy clone)");

            return new VenomResult(fight.Ticks(VexirasVenom.EffectId)[0].Value / critDamage, clones.Count == 2 && clones.All(hit => hit.IsCrit));
        }

        var critClonesScenario = Venom(1.0);
        var plainClonesScenario = Venom(0.0);

        using var check = new Checks();
        check.True(critClonesScenario.ClonesCrit);
        check.False(plainClonesScenario.ClonesCrit);
        check.Ratio(1.0, critClonesScenario.TickOverCrit / plainClonesScenario.TickOverCrit);
    }

    [Fact]
    public void Vexiras_Venom_Ticks_Never_Crit()
    {
        var fight = StepFights.Mara(crit: 1.0, legendaries: [VexirasVenom.LegsItemId]);
        fight.Set(Mara.ComboPoints, 3);

        fight.Cast<QueensFang>();
        fight.Wait(8);
        var ticks = fight.Ticks(VexirasVenom.EffectId);

        using var check = new Checks(fight);
        check.True(ticks.Count > 0);
        foreach (var tick in ticks) check.False(tick.IsCrit, what: "a venom tick is a crit");
    }

    private static StepDriver DrenchedInBloodFight()
    {
        var fight = StepFights.Mara(spirit: 0.2, legendaries: [DrenchedInBlood.ChestItemId]);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        return fight;
    }

    private static double CastRefundingQueensFang(StepDriver fight)
    {
        fight.Set(Mara.ComboPoints, 6);
        fight.Set(Mara.Energy, 100);
        fight.Cast<QueensFang>();
        fight.Wait(0.5);
        return fight.Gains("Spirit").Last().Time.TotalSeconds;
    }

    [Fact]
    public void A_Spirit_Refund_Grants_Drenched_In_Blood()
    {
        var fight = DrenchedInBloodFight();
        Assert.False(fight.Has(DrenchedInBlood.Buff));

        CastRefundingQueensFang(fight);

        Assert.True(fight.Has(DrenchedInBlood.Buff));
    }

    [Fact]
    public void Drenched_In_Blood_Gives_24_Percent_Expertise()
    {
        var fight = DrenchedInBloodFight();
        var before = fight.Expertise();

        CastRefundingQueensFang(fight);

        AssertRatio(0.24, fight.Expertise() - before);
    }

    [Fact]
    public void Drenched_In_Blood_Lasts_8_Seconds()
    {
        var fight = DrenchedInBloodFight();

        var refund = CastRefundingQueensFang(fight);

        fight.WaitUntil(refund + 8 - 0.1);
        Assert.True(fight.Has(DrenchedInBlood.Buff));
        fight.WaitUntil(refund + 8 + 0.1);
        Assert.False(fight.Has(DrenchedInBlood.Buff));
    }

    [Fact]
    public void A_Second_Refund_Restarts_Drenched_In_Blood_Without_Stacking_It()
    {
        var fight = DrenchedInBloodFight();
        var before = fight.Expertise();

        var first = CastRefundingQueensFang(fight);
        fight.WaitUntil(first + 4);
        var second = CastRefundingQueensFang(fight);

        using var check = new Checks(fight);
        check.Ratio(0.24, fight.Expertise() - before);
        fight.WaitUntil(first + 8 + 0.1);
        check.True(fight.Has(DrenchedInBlood.Buff), "still up after the first refund's 8 seconds");
        fight.WaitUntil(second + 8 - 0.1);
        check.True(fight.Has(DrenchedInBlood.Buff), "up until 8 seconds after the second");
        fight.WaitUntil(second + 8 + 0.1);
        check.False(fight.Has(DrenchedInBlood.Buff), "gone 8 seconds after the second");
    }
}
