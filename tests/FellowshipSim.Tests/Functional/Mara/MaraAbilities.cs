using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Tests.Functional;

public class MaraAbilities
{
    [Theory]
    [InlineData("Queen's Fang")]
    [InlineData("Arachnid Assault")]
    [InlineData("Hemorrhaging Strike")]
    [InlineData("Widow's Bite")]
    [InlineData("Skittering Blades")]
    [InlineData("Backstab")]
    public void Damaging_Abilities_Deal_Damage(string ability)
    {
        var f = StepFights.Mara();
        f.Set(Mara.ComboPoints, 3);

        f.Cast(ability);

        Assert.NotEmpty(f.Damage(ability));
        Assert.All(f.Damage(ability), hit => Assert.True(hit.Value > 0));
    }

    [Theory]
    [InlineData("Queen's Fang")]
    [InlineData("Hemorrhaging Strike")]
    [InlineData("Widow's Bite")]
    [InlineData("Backstab")]
    public void Single_Target_Abilities_Hit_Only_The_Chosen_Enemy(string ability)
    {
        var f = StepFights.Mara(enemies: 2);
        f.Set(Mara.ComboPoints, 3);
        var second = f.Enemies()[1];

        f.Cast(ability, target: second);

        Assert.NotEmpty(f.Damage(ability));
        Assert.All(f.Damage(ability), hit => Assert.Equal(second.Name, hit.Target));
    }

    [Theory]
    [InlineData("Skittering Blades")]
    [InlineData("Arachnid Assault")]
    public void Area_Abilities_Hit_Every_Enemy(string ability)
    {
        var f = StepFights.Mara(enemies: 3);
        f.Set(Mara.ComboPoints, 3);

        f.Cast(ability);

        Assert.Equal(3, f.Damage(ability).Select(hit => hit.Target).Distinct().Count());
    }

    [Theory]
    [InlineData("Skittering Blades")]
    [InlineData("Arachnid Assault")]
    public void Area_Abilities_Fall_Off_Beyond_8_Enemies(string ability)
    {
        List<StepEvent> Hits(int enemies)
        {
            var f = StepFights.Mara(enemies: enemies).WithoutDamageSpread();
            f.Set(Mara.ComboPoints, 3);
            f.Cast(ability);
            return f.Damage(ability);
        }

        var twoEnemyHits = Hits(2);
        var eightEnemyHits = Hits(8);
        var twelveEnemyHits = Hits(12);

        using var check = new Checks();
        check.Equal(8, eightEnemyHits.Count);
        check.Equal(12, twelveEnemyHits.Count);
        check.Ratio(1.0, eightEnemyHits[0].Value / twoEnemyHits[0].Value);
        check.Ratio(Math.Sqrt(8.0 / 12.0), twelveEnemyHits[0].Value / eightEnemyHits[0].Value);
    }

    [Fact]
    public void Widows_Bite_Strikes_Twice_Right_Hand_Then_Left()
    {
        var f = StepFights.Mara().WithoutDamageSpread();

        f.Cast<WidowsBite>();
        var hits = f.Damage<WidowsBite>();

        Assert.Equal(2, hits.Count);
        Assert.True(hits[1].Value < hits[0].Value);
    }

    [Theory]
    [InlineData("Queen's Fang", 2)]
    [InlineData("Queen's Fang", 3)]
    [InlineData("Queen's Fang", 6)]
    [InlineData("Arachnid Assault", 2)]
    [InlineData("Arachnid Assault", 3)]
    [InlineData("Arachnid Assault", 6)]
    public void Finishers_Deal_20_Percent_More_Per_Combo_Point(string ability, int points)
    {
        double Hit(int comboPoints)
        {
            var f = StepFights.Mara().WithoutDamageSpread();
            f.Set(Mara.ComboPoints, comboPoints);
            f.Cast(ability);
            return f.Damage(ability).First().Value;
        }

        AssertRatio((1 + 0.2 * points) / 1.2, Hit(points) / Hit(1));
    }

    [Theory]
    [InlineData("Queen's Fang")]
    [InlineData("Arachnid Assault")]
    public void Finishers_Spend_All_Combo_Points(string ability)
    {
        var f = StepFights.Mara();
        f.Set(Mara.ComboPoints, 4);

        f.Cast(ability);

        Assert.Equal(0, f.Amount(Mara.ComboPoints), 0.01);
    }

    [Fact]
    public void Hemorrhaging_Strikes_Hit_Does_Not_Grow_With_Combo_Points()
    {
        double Hit(int comboPoints)
        {
            var f = StepFights.Mara().WithoutDamageSpread();
            f.Set(Mara.ComboPoints, comboPoints);
            f.Cast<HemorrhagingStrike>();
            return f.Damage<HemorrhagingStrike>().First().Value;
        }

        Assert.Equal(Hit(1), Hit(6), 1e-6);
    }

    [Theory]
    [InlineData(1, 15)]
    [InlineData(3, 21)]
    [InlineData(6, 30)]
    public void The_Bleed_Lasts_12_Seconds_Plus_3_Per_Combo_Point(int points, double seconds)
    {
        var f = StepFights.Mara();
        f.Set(Mara.ComboPoints, points);

        f.Cast<HemorrhagingStrike>();
        double end = f.CompletedAt("Hemorrhaging Strike") + seconds;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Hemorrhage"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Hemorrhage"));
    }

    [Fact]
    public void The_Bleed_Ticks_Every_3_Seconds()
    {
        var f = StepFights.Mara();
        f.Set(Mara.ComboPoints, 1);

        f.Cast<HemorrhagingStrike>();
        double start = f.CompletedAt("Hemorrhaging Strike");
        f.Wait(7);
        var ticks = f.Damage("Hemorrhage");

        using var check = new Checks(f);
        check.True(ticks.Count >= 2, "two ticks");
        check.Seconds(start + 3, ticks[0].Time.TotalSeconds);
        check.Seconds(3, (ticks[1].Time - ticks[0].Time).TotalSeconds);
    }

    [Theory]
    [InlineData(6, 5.0, 6)]
    [InlineData(1, 12.0, 6)]
    [InlineData(6, 1.0, 1)]
    public void Refreshing_The_Bleed_Carries_Over_Up_To_30_Percent(int firstPoints, double wait, int points)
    {
        var f = StepFights.Mara();

        f.Set(Mara.ComboPoints, firstPoints);
        f.Cast<HemorrhagingStrike>();
        double firstEnd = f.CompletedAt("Hemorrhaging Strike") + 12 + 3 * firstPoints;
        f.Wait(wait);
        f.Set(Mara.ComboPoints, points);
        f.Cast<HemorrhagingStrike>();
        double refresh = f.CompletedAt("Hemorrhaging Strike");
        double duration = 12 + 3 * points;
        double end = refresh + duration + Math.Min(firstEnd - refresh, 0.3 * duration);

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Hemorrhage"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Hemorrhage"));
    }

    [Fact]
    public void Recasting_Hemorrhaging_Strike_Keeps_The_Bleeds_Ticks_On_Time()
    {
        var f = StepFights.Mara();

        f.FillResources();
        f.Cast<HemorrhagingStrike>();
        double first = f.CompletedAt("Hemorrhaging Strike");
        while (f.Seconds() < first + 12)
        {
            f.FillResources();
            f.Cast<HemorrhagingStrike>();
        }

        var ticks = f.Damage("Hemorrhage").Where(tick => tick.Time.TotalSeconds < first + 12.5).ToList();
        using var check = new Checks(f);
        check.Equal(4, ticks.Count);
        for (int i = 0; i < ticks.Count; i++) check.Seconds(first + 3 * (i + 1), ticks[i].Time.TotalSeconds, what: $"tick {i + 1}");
    }

    [Theory]
    [InlineData("Stealth Backstab")]
    [InlineData("Widow's Bite")]
    [InlineData("Stealth Skittering Blades")]
    public void An_Attack_Ends_Stealth(string ability)
    {
        var f = StepFights.Mara();

        f.Cast<BroodingShadows>();
        Assert.True(f.Has(BroodingShadows.Stealth));

        f.Cast(ability);
        Assert.False(f.Has(BroodingShadows.Stealth));
    }

    [Fact]
    public void Stealth_Replaces_Backstab_And_Skittering_Blades_And_Stops_The_Auto_Attack()
    {
        var f = StepFights.Mara();

        using var check = new Checks(f);
        check.False(f.TryCast<StealthBackstab>().Succeeded);
        check.False(f.TryCast<StealthSkitteringBlades>().Succeeded);

        f.Cast<BroodingShadows>();

        check.False(f.TryCast<Backstab>().Succeeded);
        check.False(f.TryCast<SkitteringBlades>().Succeeded);
        check.False(f.TryCast<Attack>().Succeeded);
    }

    [Fact]
    public void Stealth_Backstab_Applies_Caustic_Poison()
    {
        var f = StepFights.Mara();

        f.Cast<BroodingShadows>();
        f.Cast<StealthBackstab>();
        var poison = f.Damage("Caustic Poison").First();

        using var check = new Checks(f);
        check.True(poison.CritChance >= 1.0, "the poison always crits");
        check.Equal(6, f.Amount(Mara.ComboPoints), 0.01);
    }

    [Fact]
    public void Widows_Bite_From_Stealth_Applies_Seething_Poison()
    {
        var f = StepFights.Mara();

        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>();
        double start = f.CompletedAt("Widow's Bite");
        f.Wait(5);
        var ticks = f.Damage("Seething Poison");

        using var check = new Checks(f);
        check.True(ticks.Count >= 2, "two ticks");
        check.Seconds(start + 2, ticks[0].Time.TotalSeconds);
        check.Seconds(2.0, (ticks[1].Time - ticks[0].Time).TotalSeconds);
        f.WaitUntil(start + 60 - 0.1);
        check.True(f.HasDebuff("Seething Poison"), "up until 60 seconds");
        f.WaitUntil(start + 60 + 0.1);
        check.False(f.HasDebuff("Seething Poison"), "gone after 60 seconds");
    }

    [Fact]
    public void Seething_Poison_Is_On_One_Enemy_At_A_Time()
    {
        var f = StepFights.Mara(enemies: 2);
        var first = f.Enemies()[0];
        var second = f.Enemies()[1];

        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>(first);
        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>(second);
        f.Wait(10);
        var ticks = f.Damage("Seething Poison");

        using var check = new Checks(f);
        check.Equal(1, ticks.Select(tick => tick.Target).Where(target => target != null).Distinct().Count(target => target == second.Name));
        check.False(ticks.Any(tick => tick.Time > f.Now - SimTime.FromSeconds(8) && tick.Target == first.Name));
    }

    [Fact]
    public void Renewing_Seething_Poison_Restarts_Its_Ticks()
    {
        var f = StepFights.Mara();

        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>();
        double first = f.CompletedAt("Widow's Bite");
        while (f.Seconds() < first + 10)
        {
            f.ResetCooldown<BroodingShadows>();
            f.ResetCooldown<WidowsBite>();
            f.Cast<BroodingShadows>();
            f.Cast<WidowsBite>();
        }
        double last = f.CompletedAt("Widow's Bite");
        f.WaitUntil(last + 3);

        var ticks = f.Damage("Seething Poison");
        using var check = new Checks(f);
        check.Equal(1, ticks.Count);
        check.Seconds(last + 2, ticks[0].Time.TotalSeconds);
    }

    [Fact]
    public void Seething_Poison_Raises_The_Bleeds_Damage_By_20_Percent()
    {
        var plainScenario = StepFights.Mara().WithoutDamageSpread();
        plainScenario.Set(Mara.ComboPoints, 1);

        plainScenario.Cast<HemorrhagingStrike>();
        plainScenario.Wait(4);
        double plainBleedDamage = plainScenario.Damage("Hemorrhage").First().Value;

        var poisonedScenario = StepFights.Mara().WithoutDamageSpread();

        poisonedScenario.Cast<BroodingShadows>();
        poisonedScenario.Cast<WidowsBite>();
        poisonedScenario.Set(Mara.ComboPoints, 1);
        poisonedScenario.Cast<HemorrhagingStrike>();
        poisonedScenario.Wait(4);
        double poisonedBleedDamage = poisonedScenario.Damage("Hemorrhage").First().Value;

        AssertRatio(1.2, poisonedBleedDamage / plainBleedDamage);
    }

    [Fact]
    public void Skittering_Blades_From_Stealth_Applies_Volatile_Poison_To_Every_Enemy_Hit()
    {
        var f = StepFights.Mara(enemies: 2).WithoutDamageSpread();

        f.Cast<BroodingShadows>();
        f.Cast<StealthSkitteringBlades>();
        f.Wait(10);
        var ticks = f.Ticks(VolatilePoison.EffectId);
        var eruptions = f.Ticks(VolatilePoison.EruptionEffectId);

        using var check = new Checks(f);
        check.Equal(2, eruptions.Count);
        check.Equal(2, ticks.Select(tick => tick.Target).Distinct().Count());
        foreach (var eruption in eruptions)
            check.Ratio(4.0, eruption.Value / ticks.First(tick => tick.Target == eruption.Target).Value, what: "an eruption over a tick");
    }

    [Fact]
    public void Maiden_Of_Death_Deals_20_Percent_More_Damage_For_10_Seconds()
    {
        var f = StepFights.Mara().WithoutDamageSpread();
        f.Set(Mara.Energy, 200);

        f.Cast<SkitteringBlades>();
        double beforeDamage = f.Damage<SkitteringBlades>()[0].Value;
        f.Cast<MaidenOfDeath>();
        double end = f.CompletedAt("Maiden of Death") + 10;
        f.Cast<SkitteringBlades>();
        double duringDamage = f.Damage<SkitteringBlades>()[1].Value;

        using var check = new Checks(f);
        check.Ratio(1.2, duringDamage / beforeDamage);
        f.WaitUntil(end - 0.1);
        check.True(f.Has(MaidenOfDeath.Buff), "up until 10 seconds");
        f.WaitUntil(end + 0.1);
        check.False(f.Has(MaidenOfDeath.Buff), "gone after 10 seconds");
        f.Cast<SkitteringBlades>();
        double afterDamage = f.Damage<SkitteringBlades>()[2].Value;
        check.Ratio(1.0, afterDamage / beforeDamage);
    }

    [Theory]
    [InlineData("Backstab")]
    [InlineData("Skittering Blades")]
    [InlineData("Widow's Bite")]
    public void Maiden_Of_Death_Makes_Generators_Generate_6_Combo_Points(string ability)
    {
        var f = StepFights.Mara();

        f.Cast<MaidenOfDeath>();

        f.Cast(ability);

        Assert.Equal(6, f.Amount(Mara.ComboPoints), 0.01);
    }

    [Fact]
    public void Final_Stratagem_Refills_Resources_And_Resets_Cooldowns()
    {
        var f = StepFights.Mara();

        f.Cast<WidowsBite>();
        f.Cast<WidowsBite>();
        f.Cast<BroodingShadows>();
        f.Cast<MaidenOfDeath>();
        f.Set(Mara.Energy, 50);

        f.Cast<FinalStratagem>();

        using var check = new Checks(f);
        check.Equal(200, f.MaraOf().EnergyAt(f.Now), 0.01);
        check.Equal(6, f.Amount(Mara.ComboPoints), 0.01);
        check.Equal(3, f.Charges<WidowsBite>());
        check.Equal(2, f.Charges<BroodingShadows>());
        check.True(f.IsReady<MaidenOfDeath>());
    }

    [Fact]
    public void Macabre_Stratagem_Replaces_Final_Stratagem()
    {
        var plainScenario = StepFights.Mara();
        var talentScenario = StepFights.Mara(talents: [MacabreStratagemTalent.TalentId]);

        using var check = new Checks();
        check.False(plainScenario.TryCast<MacabreStratagem>().Succeeded);
        check.False(talentScenario.TryCast<FinalStratagem>().Succeeded);
        check.True(talentScenario.TryCast<MacabreStratagem>().Succeeded);
    }

    [Fact]
    public void Macabre_Stratagem_Gives_10_Seconds_Of_Matriarch_Macabre()
    {
        var f = StepFights.Mara(talents: [MacabreStratagemTalent.TalentId]);

        f.Cast<MacabreStratagem>();
        double end = f.CompletedAt("Macabre Stratagem") + 10;

        using var check = new Checks(f);
        check.True(f.Has(MatriarchMacabre.Buff));
        check.Equal(0.0, f.Haste(), 0.001);
        f.WaitUntil(end - 0.1);
        check.True(f.Has(MatriarchMacabre.Buff));
        f.WaitUntil(end + 0.1);
        check.False(f.Has(MatriarchMacabre.Buff));
    }

    [Fact]
    public void Macabre_Stratagem_Extends_Matriarch_Macabre_To_30_Seconds()
    {
        var f = StepFights.Mara(talents: [MacabreStratagemTalent.TalentId]);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<MatriarchMacabre>();
        double end = f.CompletedAt("Matriarch Macabre") + 30;
        f.Cast<MacabreStratagem>();

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(MatriarchMacabre.Buff));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(MatriarchMacabre.Buff));
    }

    [Fact]
    public void Matriarch_Macabre_Gives_30_Percent_Haste_And_20_Percent_Damage_For_20_Seconds()
    {
        var f = StepFights.Mara().WithoutDamageSpread();

        using var check = new Checks(f);
        check.False(f.TryCast<MatriarchMacabre>().Succeeded);

        f.Cast<SkitteringBlades>();
        double beforeDamage = f.Damage<SkitteringBlades>()[0].Value;
        f.Set(Hero.SpiritPoints, 100);
        f.Cast<MatriarchMacabre>();
        double end = f.CompletedAt("Matriarch Macabre") + 20;
        f.Cast<SkitteringBlades>();
        double duringDamage = f.Damage<SkitteringBlades>()[1].Value;

        check.Equal(0.3, f.Haste(), 0.001);
        check.Ratio(1.2, duringDamage / beforeDamage);

        f.WaitUntil(end - 0.1);
        check.True(f.Has(MatriarchMacabre.Buff), "up until 20 seconds");
        f.WaitUntil(end + 0.1);
        check.False(f.Has(MatriarchMacabre.Buff), "gone after 20 seconds");
        check.Equal(0.0, f.Haste(), 0.001);
        f.Cast<SkitteringBlades>();
        double afterDamage = f.Damage<SkitteringBlades>()[2].Value;
        check.Ratio(1.0, afterDamage / beforeDamage);
    }

    [Fact]
    public void Queens_Fang_Summons_Two_Clones_At_50_Percent()
    {
        var f = StepFights.Mara().WithoutDamageSpread();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<MatriarchMacabre>();
        f.Set(Mara.ComboPoints, 3);

        f.Cast<QueensFang>();
        f.Wait(2);
        var ownHits = f.Damage<QueensFang>();
        var cloneHits = f.Damage("Queen's Fang (shadowy clone)");

        using var check = new Checks(f);
        check.Equal(1, ownHits.Count);
        check.Equal(2, cloneHits.Count);
        foreach (var clone in cloneHits) check.Ratio(0.5, clone.Value / ownHits[0].Value, what: "a clone hit over the cast's own");
    }

    [Fact]
    public void Arachnid_Assaults_Clones_Hit_Every_Enemy_At_50_Percent_With_The_Falloff()
    {
        StepDriver Assault(int enemies)
        {
            var f = StepFights.Mara(enemies: enemies).WithoutDamageSpread();
            f.Set(Hero.SpiritPoints, 100);

            f.Cast<MatriarchMacabre>();
            f.Set(Mara.ComboPoints, 3);

            f.Cast<ArachnidAssault>();
            f.Wait(2);
            return f;
        }

        double eightEnemyHit = Assault(8).Damage<ArachnidAssault>()[0].Value;
        var tenEnemyScenario = Assault(10);
        var cloneHits = tenEnemyScenario.Damage("Arachnid Assault (shadowy clone)");

        using var check = new Checks(tenEnemyScenario);
        check.Equal(10, tenEnemyScenario.Damage<ArachnidAssault>().Count);
        check.Equal(20, cloneHits.Count);
        foreach (var clone in cloneHits)
            check.Ratio(0.5 * Math.Sqrt(8.0 / 10.0), clone.Value / eightEnemyHit, what: "a clone hit over a cast's hit on 8 enemies");
    }

    private static double FirstDamageOf(string effect, double haste)
    {
        var talents = effect switch
        {
            "Corrosive Spill" => new[] { CorrosiveSpill.TalentId },
            "Seething Burst" => new[] { SeethingBurst.TalentId },
            _ => Array.Empty<int>(),
        };
        var f = StepFights.Mara(haste: haste, talents: talents).WithoutDamageSpread();
        f.ForceProcs(key => key is CorrosiveSpill.ProcKey or SeethingBurst.ProcKey ? true : null);

        switch (effect)
        {
            case "Hemorrhage":
                f.Set(Mara.ComboPoints, 1);
                f.Cast<HemorrhagingStrike>();
                break;
            case "Caustic Poison":
                f.Cast<BroodingShadows>();
                f.Cast<StealthBackstab>();
                break;
            case "Seething Poison" or "Seething Burst":
                f.Cast<BroodingShadows>();
                f.Cast<WidowsBite>();
                break;
            case "Volatile Poison" or "Volatile Poison eruption":
                f.Cast<BroodingShadows>();
                f.Cast<StealthSkitteringBlades>();
                break;
            case "Corrosive Spill":
                f.Set(Mara.ComboPoints, 3);
                f.Cast<QueensFang>();
                break;
        }
        f.Wait(10);

        return effect switch
        {
            "Volatile Poison" => f.Ticks(VolatilePoison.EffectId)[0].Value,
            "Volatile Poison eruption" => f.Ticks(VolatilePoison.EruptionEffectId)[0].Value,
            "Corrosive Spill" => f.Ticks(CorrosiveSpill.DamageEffectId)[0].Value,
            _ => f.Damage(effect).First().Value,
        };
    }

    [Theory]
    [InlineData("Hemorrhage", 0.2)]
    [InlineData("Hemorrhage", 0.4)]
    [InlineData("Caustic Poison", 0.2)]
    [InlineData("Caustic Poison", 0.4)]
    [InlineData("Seething Poison", 0.2)]
    [InlineData("Seething Poison", 0.4)]
    [InlineData("Volatile Poison", 0.2)]
    [InlineData("Volatile Poison", 0.4)]
    [InlineData("Volatile Poison eruption", 0.2)]
    [InlineData("Volatile Poison eruption", 0.4)]
    [InlineData("Corrosive Spill", 0.2)]
    [InlineData("Corrosive Spill", 0.4)]
    [InlineData("Seething Burst", 0.2)]
    [InlineData("Seething Burst", 0.4)]
    public void Creeping_Death_Raises_Poison_And_Bleed_Damage_By_Half_The_Haste(string effect, double haste)
    {
        AssertRatio(1 + 0.5 * haste, FirstDamageOf(effect, haste) / FirstDamageOf(effect, 0));
    }

    [Theory]
    [InlineData("Queen's Fang")]
    [InlineData("Skittering Blades")]
    public void Creeping_Death_Leaves_Direct_Hits_Alone(string ability)
    {
        double Hit(double haste)
        {
            var f = StepFights.Mara(haste: haste).WithoutDamageSpread();
            f.Set(Mara.ComboPoints, 3);
            f.Cast(ability);
            return f.Damage(ability).First().Value;
        }

        AssertRatio(1.0, Hit(0.4) / Hit(0));
    }
}
