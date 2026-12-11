using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;

namespace FellowshipSim.Tests.Functional;

public class GundeTalents
{
    private static double PlainHit<T>() where T : Ability
    {
        var f = StepFights.Gunde().WithoutDamageSpread();
        f.Cast<T>();
        f.Wait(0.3);
        return f.Damage<T>().First().Value;
    }

    [Fact]
    public void Deaths_Arc_Resets_Blood_Arc_And_Gives_The_Next_One_100_Percent_Crit()
    {
        var f = StepFights.Gunde(talents: [DeathsArc.TalentId]);
        var procs = f.ForceProcs(key => key == DeathsArc.ProcKey ? true : null);

        f.Cast<BloodArc>();

        Assert.All(procs.ChancesOf(DeathsArc.ProcKey), chance => Assert.Equal(0.3, chance, 1e-9));
        Assert.True(f.IsReady<BloodArc>());

        f.Cast<BloodArc>();

        var hits = f.Damage<BloodArc>();
        Assert.Equal(1.0, hits[1].CritChance - hits[0].CritChance, 1e-9);
    }

    [Fact]
    public void Deaths_Arcs_Crit_Is_Used_Up_By_One_Blood_Arc()
    {
        var f = StepFights.Gunde(talents: [DeathsArc.TalentId]);
        f.ForceProcs(key => key == DeathsArc.ProcKey ? true : null);

        f.Cast<BloodArc>();
        f.ForceProcs(key => key == DeathsArc.ProcKey ? false : null);

        f.Cast<BloodArc>();
        f.Wait(9);
        f.Cast<BloodArc>();

        var hits = f.Damage<BloodArc>();
        using var check = new Checks(f);
        check.Equal(1.0, hits[1].CritChance - hits[0].CritChance);
        check.Equal(0.0, hits[2].CritChance - hits[0].CritChance);
    }

    [Fact]
    public void Ravens_Precision_Explodes_On_Every_Blood_Feather()
    {
        var f = StepFights.Gunde(talents: [RavensPrecision.TalentId]).WithoutDamageSpread();
        f.ForceProcs(key => key == Core.Heroes.Gunde.Gunde.FeatherProcKey ? true : null);

        f.Cast<ReaversEdge>();
        f.Wait(3.0);

        var explosions = f.Ticks(RavensPrecision.DamageEffectId);
        Assert.Single(explosions);
        Assert.True(explosions[0].Value > 0);
    }

    [Fact]
    public void Ravens_Precision_Falls_Off_Beyond_5_Enemies()
    {
        double Explosion(int enemies)
        {
            var f = StepFights.Gunde(enemies: enemies, talents: [RavensPrecision.TalentId]).WithoutDamageSpread();
            f.ForceProcs(key => key == Core.Heroes.Gunde.Gunde.FeatherProcKey ? true : null);
            f.Cast<ReaversEdge>();
            f.Wait(3.0);
            return f.Ticks(RavensPrecision.DamageEffectId)[0].Value;
        }

        AssertRatio(Math.Sqrt(5.0 / 10.0), Explosion(10) / Explosion(5));
    }

    [Fact]
    public void Grim_Harvest_Resets_Grim_Carve_And_Gives_The_Next_One_100_Percent_Crit()
    {
        var f = StepFights.Gunde(talents: [GrimHarvest.TalentId]);
        f.ForceProcs(key => key == GrimHarvest.ProcKey ? false : null);

        f.Cast<GrimCarve>();
        f.Wait(1.5);
        f.ForceProcs(key => key == GrimHarvest.ProcKey ? true : null);
        f.Cast<HeartSplitter>();

        Assert.True(f.IsReady<GrimCarve>());

        f.Cast<GrimCarve>();
        f.Wait(1.5);

        var spins = f.Damage<GrimCarve>();
        Assert.Equal(1.0, spins[3].CritChance - spins[0].CritChance, 1e-9);
    }

    [Theory]
    [InlineData("Reaver's Edge")]
    [InlineData("Blood Arc")]
    [InlineData("Heart Splitter")]
    [InlineData("Rupture")]
    public void Grim_Harvest_Rolls_A_6_Percent_Chance_On_Each_Cast(string ability)
    {
        var f = StepFights.Gunde(talents: [GrimHarvest.TalentId]);
        var procs = f.ForceProcs(_ => null);

        f.Cast(ability);

        var chances = procs.ChancesOf(GrimHarvest.ProcKey);
        Assert.Single(chances);
        Assert.Equal(0.06, chances[0], 1e-9);
    }

    [Fact]
    public void Sundered_Flesh_Deals_The_Enemys_Health_After_A_Rend_Tick_When_Rend_Exceeds_It()
    {
        double plainHit = PlainHit<ReaversEdge>();
        StepDriver Fight(int[] talents)
        {
            var f = StepFights.Gunde(talents: talents).WithoutDamageSpread();
            f.Enemy.MaxHealth = 1.4 * plainHit;
            f.Enemy.CurrentHealth = 1.4 * plainHit;
            f.Cast<ReaversEdge>();
            return f;
        }

        var sunderedScenario = Fight([SunderedFlesh.TalentId]);
        var plainScenario = Fight([]);

        using var check = new Checks();
        check.Equal(0, sunderedScenario.Damage("Rend").Count, what: "Rend damage at once from the hit");
        double healthAfterHit = sunderedScenario.Enemy.CurrentHealth;

        sunderedScenario.Wait(Rend.TickSeconds);
        plainScenario.Wait(Rend.TickSeconds);
        var rend = sunderedScenario.Damage("Rend");
        var sundered = sunderedScenario.Ticks(3209);
        check.Equal(1, rend.Count, what: "Rend hits after the first tick");
        check.Equal(1, sundered.Count, what: "Sundered Flesh hits after the first tick");
        if (rend.Count == 1 && sundered.Count == 1) check.Ratio(1.0, sundered[0].Value / (healthAfterHit - rend[0].Value + 1.0));
        check.Equal(1, plainScenario.Damage("Rend").Count, what: "Rend hits after the first tick without the talent");

        sunderedScenario.Wait(40);
        plainScenario.Wait(40);
        check.Equal(plainScenario.Damage("Rend").Count, sunderedScenario.Damage("Rend").Count, what: "Rend hits in the whole fight");
        check.Equal(1, sunderedScenario.Ticks(3209).Count, what: "Sundered Flesh hits in the whole fight");
    }

    [Fact]
    public void Crimson_Strikes_Empowers_The_Next_Rend_Ability_By_15_Percent_Until_Used()
    {
        double plainReaverDamage = PlainHit<ReaversEdge>();
        var f = StepFights.Gunde(talents: [CrimsonStrikes.TalentId]).WithoutDamageSpread();

        f.Cast<BloodArc>();
        f.Wait(20);

        f.Cast<ReaversEdge>();
        f.Wait(5);
        f.Cast<ReaversEdge>();

        var hits = f.Damage<ReaversEdge>();
        using var check = new Checks(f);
        check.Ratio(1.15, hits[0].Value / plainReaverDamage);
        check.Ratio(1.0, hits[1].Value / plainReaverDamage);
    }

    [Fact]
    public void Crimson_Strikes_Empowers_Every_Spin_Of_Grim_Carve()
    {
        double plainSpinDamage = PlainHit<GrimCarve>();
        var f = StepFights.Gunde(talents: [CrimsonStrikes.TalentId]).WithoutDamageSpread();

        f.Cast<BloodArc>();

        f.Cast<GrimCarve>();
        f.Wait(1.5);

        Assert.All(f.Damage<GrimCarve>(), spin => AssertRatio(1.15, spin.Value / plainSpinDamage));
    }

    [Fact]
    public void Crimson_Strikes_Does_Not_Interact_With_Bloodbound_Spirit()
    {
        var plainScenario = StepFights.Gunde().WithoutDamageSpread();
        plainScenario.Set(Hero.SpiritPoints, 100);

        plainScenario.Cast<BloodboundSpirit>();
        plainScenario.Wait(1);
        double plainSpiritDamage = plainScenario.Damage<BloodboundSpirit>().First().Value;
        double plainReaverDamage = PlainHit<ReaversEdge>();

        var crimsonScenario = StepFights.Gunde(talents: [CrimsonStrikes.TalentId]).WithoutDamageSpread();

        crimsonScenario.Cast<BloodArc>();
        crimsonScenario.Set(Hero.SpiritPoints, 100);

        crimsonScenario.Cast<BloodboundSpirit>();
        crimsonScenario.Wait(1);
        crimsonScenario.Cast<ReaversEdge>();
        double crimsonSpiritDamage = crimsonScenario.Damage<BloodboundSpirit>().First().Value;
        double crimsonReaverDamage = crimsonScenario.Damage<ReaversEdge>().First().Value;

        using var check = new Checks(crimsonScenario);
        check.Ratio(1.0, crimsonSpiritDamage / plainSpiritDamage);
        check.Ratio(1.15, crimsonReaverDamage / plainReaverDamage);
    }

    [Fact]
    public void Crimson_Strikes_And_Serrated_Edge_Empower_The_Same_Cast()
    {
        double plainReaverDamage = PlainHit<ReaversEdge>();
        double rend = GundeRend.Added(f => f.Cast<BloodArc>(), f => f.Cast<ReaversEdge>(), out var f, [CrimsonStrikes.TalentId]);
        double reaverDamage = f.Damage<ReaversEdge>().First().Value;

        using var check = new Checks(f);
        check.Ratio(1.15, reaverDamage / plainReaverDamage);
        check.Ratio(0.7, rend / reaverDamage);
    }

    [Fact]
    public void Deep_Rend_Ticks_10_Percent_Faster_For_10_Percent_More()
    {
        var f = StepFights.Gunde(talents: [DeepRend.TalentId]).WithoutDamageSpread();

        f.Cast<Rupture>();
        double applied = 0.5 * f.Damage<Rupture>().First().Value;
        f.Wait(32);

        var ticks = f.Damage("Rend");
        using var check = new Checks(f);
        check.Equal(11, ticks.Count);
        for (int i = 0; i < Math.Min(11, ticks.Count); i++)
            check.Equal(2.733 * (i + 1), ticks[i].Time.TotalSeconds, 0.05, what: $"tick {i + 1}");
        check.Ratio(1.1, ticks.Sum(tick => tick.Value) / applied);
    }

    [Fact(Skip = "Per the user: the tooltip may be wrong and Deep Rend's 1.1 on Owed in Blood's Rend may be real")]
    public void Deep_Rend_Does_Not_Change_The_Rend_Stacks_Owed_In_Blood_Adds()
    {
        void TenStacks(StepDriver fight)
        {
            fight.Apply(OwedInBlood.Buff, stacks: 10);
            fight.Cast<OwedInBlood>();
        }
        double plainRend = GundeRend.Of(TenStacks);
        var f = StepFights.Gunde(talents: [DeepRend.TalentId]).WithoutDamageSpread();
        TenStacks(f);
        double deepRend = GundeRend.Dealt(f);

        using var check = new Checks(f);
        check.Equal(11, f.Damage("Rend").Count);
        check.Ratio(1.0, deepRend / plainRend);
    }

    [Fact]
    public void Slaughter_Counts_Deep_Rends_Extra_Damage()
    {
        var f = StepFights.Gunde(talents: [DeepRend.TalentId]).WithoutDamageSpread();

        f.Cast<ReaversEdge>();
        double applied = 0.5 * f.Damage<ReaversEdge>().First().Value;

        f.Cast<Slaughter>();
        f.Wait(3.5);

        AssertRatio(1.6 * 1.1, f.Ticks(Slaughter.DotEffectId).Sum(tick => tick.Value) / applied);
    }

    [Fact]
    public void Darkening_Hearts_Adds_10_Percent_Damage_And_100_Percent_Crit_Below_30_Percent_Health()
    {
        double plainSplitterDamage = PlainHit<HeartSplitter>();
        double CritChance(double health)
        {
            var f = StepFights.Gunde(talents: [DarkeningHearts.TalentId]);
            f.SetHealth(health);
            f.Cast<HeartSplitter>();
            return f.Damage<HeartSplitter>()[0].CritChance;
        }

        var darkeningScenario = StepFights.Gunde(talents: [DarkeningHearts.TalentId]).WithoutDamageSpread();

        darkeningScenario.Cast<HeartSplitter>();
        double darkeningSplitterDamage = darkeningScenario.Damage<HeartSplitter>().First().Value;

        using var check = new Checks();
        check.Ratio(1.1, darkeningSplitterDamage / plainSplitterDamage);
        check.Equal(1.0, CritChance(0.2) - CritChance(0.4));
    }

    [Fact]
    public void Rupture_Gives_2_Stacks_Of_Murder_Of_Crows()
    {
        var f = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        Assert.Equal(0, f.Stacks(MurderOfCrows.Buff));

        f.Cast("Rupture");

        Assert.Equal(2, f.Stacks(MurderOfCrows.Buff));
    }

    [Theory]
    [InlineData("Double Strike")]
    [InlineData("Reaver's Edge")]
    [InlineData("Blood Arc")]
    [InlineData("Grim Carve")]
    [InlineData("Heart Splitter")]
    public void An_Ability_That_Applies_Rend_Uses_A_Stack_And_Always_Triggers_A_Spirit_Refund(string ability)
    {
        var f = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        f.FillResources();

        f.Cast("Rupture");

        f.Cast(ability);
        f.Wait(1);

        using var check = new Checks(f);
        check.Equal(1, f.Stacks(MurderOfCrows.Buff));
        check.Equal(1, f.Stacks(Hero.RisingSpirit));
    }

    [Fact]
    public void An_Ability_Uses_A_Stack_Instead_Of_Rolling_For_A_Spirit_Refund()
    {
        var f = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.FillResources();

        f.Cast("Rupture");
        f.Wait(1);
        int rupturesRolls = procs.ChancesOf(Hero.SpiritRefundProc).Count;

        f.Cast("Double Strike");
        f.Wait(1);

        using var check = new Checks(f);
        check.Equal(rupturesRolls, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
        check.Equal(1, f.Stacks(MurderOfCrows.Buff));
        check.Equal(2, f.Stacks(Hero.RisingSpirit));
    }

    [Fact]
    public void Two_Stacks_Give_Two_Certain_Spirit_Refunds()
    {
        var f = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        f.FillResources();

        f.Cast("Rupture");

        f.Cast("Double Strike");
        f.Cast("Blood Arc");
        f.Cast("Heart Splitter");
        f.Wait(1);

        using var check = new Checks(f);
        check.Equal(0, f.Stacks(MurderOfCrows.Buff));
        check.Equal(2, f.Stacks(Hero.RisingSpirit));
    }

    [Theory]
    [InlineData("Jawbreaker")]
    [InlineData("Reign in Blood")]
    public void An_Ability_That_Applies_No_Rend_Uses_No_Stack(string ability)
    {
        var f = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        f.FillResources();

        f.Cast("Rupture");

        f.Cast(ability);
        f.Wait(1);

        Assert.Equal(2, f.Stacks(MurderOfCrows.Buff));
    }

    [Fact]
    public void Massacre_Gives_A_Quarter_Percent_Spirit_Per_Rend_Consumed_For_8_Seconds()
    {
        var f = StepFights.Gunde(enemies: 3, talents: [Massacre.TalentId]);

        f.Cast<ReaversEdge>();

        f.Cast<Slaughter>();
        double end = f.CompletedAt("Slaughter") + 8;

        using var check = new Checks(f);
        check.Equal(0.0075, f.Spirit(), 1e-9);
        f.WaitUntil(end - 0.1);
        check.Equal(0.0075, f.Spirit(), 1e-9);
        f.WaitUntil(end + 0.1);
        check.Equal(0.0, f.Spirit(), 1e-9);
    }

    [Fact]
    public void Slayers_Grin_Takes_0_4_Seconds_Off_Rupture_Per_Feather()
    {
        var f = StepFights.Gunde(spirit: 0.2, talents: [SlayersGrin.TalentId]);
        int feathers = 0;
        f.ForceProcs(key => key == Core.Heroes.Gunde.Gunde.FeatherProcKey ? feathers++ < 5 : null);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);

        f.Cast<Rupture>();
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        f.Cast<ReaversEdge>();

        double end = f.CompletedAt("Rupture") + 60 - 2;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<Rupture>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<Rupture>());
    }

    [Fact]
    public void Frenzied_Reign_Adds_25_Percent_To_Rend_During_Reign_In_Blood()
    {
        var f = StepFights.Gunde(talents: [FrenziedReign.TalentId]);

        f.Cast<ReignInBlood>();

        f.Cast<DoubleStrike>();
        double rend = GundeRend.Dealt(f);

        AssertRatio(1.05, rend / f.Damage<DoubleStrike>().Sum(hit => hit.Value));
    }

    [Fact]
    public void Heart_Splitter_Under_Every_Rend_Bonus_Applies_185_Percent()
    {
        double rend = GundeRend.Added(f =>
        {
            f.Cast<BloodArc>();
            f.Cast<ReignInBlood>();
        }, f => f.Cast<HeartSplitter>(), out var f, [FrenziedReign.TalentId, SuperiorSerration.TalentId]);

        AssertRatio(1.85, rend / f.Damage<HeartSplitter>().First().Value);
    }

    [Fact]
    public void Bloodbath_Triples_Reign_In_Blood_Cooldown_Recovery_For_3_Seconds()
    {
        var f = StepFights.Gunde(talents: [Bloodbath.TalentId]);

        f.Cast<ReignInBlood>();
        double end = f.CompletedAt("Reign in Blood") + 90 - 2 * 3;
        f.Cast<GrimCarve>();

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<ReignInBlood>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<ReignInBlood>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(50)]
    public void Bloodcraze_Pulses_Twice_For_150_Percent_More_Per_Stack(int stacks)
    {
        StepDriver Fight(int stacks)
        {
            var fight = StepFights.Gunde(talents: [Bloodcraze.TalentId]).WithoutDamageSpread();
            fight.Apply(OwedInBlood.Buff, stacks: stacks);
            fight.Cast<OwedInBlood>();
            fight.Wait(7);
            return fight;
        }
        var f = Fight(stacks);
        var twoStacksPulses = Fight(2).Ticks(Bloodcraze.DamageEffectId);

        var pulses = f.Ticks(Bloodcraze.DamageEffectId);
        Assert.Equal(2, pulses.Count);
        using var check = new Checks(f);
        check.Equal(3.0, pulses[0].Time.TotalSeconds, 0.05);
        check.Equal(6.0, pulses[1].Time.TotalSeconds, 0.05);
        for (int i = 0; i < pulses.Count; i++)
            check.Ratio((1 + 1.5 * stacks) / (1 + 1.5 * 2), pulses[i].Value / twoStacksPulses[i].Value, what: $"pulse {i + 1}");
    }

    [Fact]
    public void Oathshatter_Adds_30_Percent_Crit_And_Explodes_Exsanguinate_On_A_Crit()
    {
        const double baseCrit = 0.25, bonus = 0.3;

        var plainScenario = StepFights.Gunde(enemies: 3, crit: baseCrit).WithoutDamageSpread();

        plainScenario.Cast<HeartSplitter>(crit: false);
        var plainSplit = plainScenario.Damage<HeartSplitter>()[0];

        var oathshatterScenario = StepFights.Gunde(enemies: 3, talents: [Oathshatter.TalentId], crit: baseCrit).WithoutDamageSpread();

        oathshatterScenario.Cast<HeartSplitter>(crit: true);
        var split = oathshatterScenario.Damage<HeartSplitter>()[0];
        var exsanguinates = oathshatterScenario.Damage("Exsanguinate");

        using var check = new Checks();
        check.Equal(baseCrit, plainSplit.CritChance);
        check.Equal(baseCrit + bonus, split.CritChance);
        check.False(plainSplit.IsCrit);
        check.True(split.IsCrit);
        check.Equal(1, plainScenario.Damage("Exsanguinate").Count);
        check.Equal(3, exsanguinates.Count);
        var onTarget = exsanguinates.Single(hit => hit.Target == oathshatterScenario.Enemy.Name);
        var explosions = exsanguinates.Where(hit => hit.Target != oathshatterScenario.Enemy.Name).ToList();
        check.Equal(2, explosions.Count);
        foreach (var explosion in explosions) check.Ratio(0.5, explosion.Value / onTarget.Value, what: $"explosion on {explosion.Target}");
    }

    [Fact]
    public void Oathshatter_Explosion_Falls_Off_Beyond_10_Other_Enemies()
    {
        double Explosion(int enemies)
        {
            var f = StepFights.Gunde(enemies: enemies, talents: [Oathshatter.TalentId]).WithoutDamageSpread();
            f.Cast<HeartSplitter>(crit: true);
            return f.Damage("Exsanguinate").First(hit => hit.Target != f.Enemy.Name).Value;
        }

        AssertRatio(Math.Sqrt(10.0 / 12.0), Explosion(13) / Explosion(9));
    }

    [Fact]
    public void Carnage_Takes_1_Second_Off_Four_Cooldowns_Per_Spin_And_Adds_25_Percent_Damage()
    {
        double plainSpinDamage = PlainHit<GrimCarve>();
        var f = StepFights.Gunde(talents: [Carnage.TalentId]).WithoutDamageSpread();

        f.Cast<Rupture>();
        double ruptureEnd = f.CompletedAt("Rupture") + 60 - 3;
        f.Cast<HeartSplitter>();
        double heartSplitterEnd = f.CompletedAt("Heart Splitter") + 12 - 3;
        f.Cast<BloodArc>();
        double bloodArcEnd = f.CompletedAt("Blood Arc") + 9 - 3;

        f.Cast<GrimCarve>();
        f.Wait(1.5);

        using var check = new Checks(f);
        foreach (var spin in f.Damage<GrimCarve>()) check.Ratio(1.25, spin.Value / plainSpinDamage, what: $"spin at {spin.Time.TotalSeconds:F3}s");
        f.WaitUntil(bloodArcEnd - 0.1);
        check.False(f.IsReady<BloodArc>());
        f.WaitUntil(bloodArcEnd + 0.1);
        check.True(f.IsReady<BloodArc>());
        f.WaitUntil(heartSplitterEnd - 0.1);
        check.False(f.IsReady<HeartSplitter>());
        f.WaitUntil(heartSplitterEnd + 0.1);
        check.True(f.IsReady<HeartSplitter>());
        f.WaitUntil(ruptureEnd - 0.1);
        check.False(f.IsReady<Rupture>());
        f.WaitUntil(ruptureEnd + 0.1);
        check.True(f.IsReady<Rupture>());
    }

    [Fact]
    public void Superior_Serration_Makes_Serrated_Edge_Add_30_Percent()
    {
        double rend = GundeRend.Added(f => f.Cast<BloodArc>(), f => f.Cast<ReaversEdge>(), out var f, [SuperiorSerration.TalentId]);

        AssertRatio(0.8, rend / f.Damage<ReaversEdge>().First().Value);
    }

    [Theory]
    [InlineData(-0.1, 1.06)]
    [InlineData(0.1, 1.0)]
    public void Ancestral_Instinct_Gives_6_Percent_Main_Stat_For_6_Seconds(double offset, double multiplier)
    {
        double plainWarboundDamage = PlainHit<Warbound>();
        var f = StepFights.Gunde(talents: [AncestralInstinct.TalentId]).WithoutDamageSpread();
        var procs = f.ForceProcs(key => key == AncestralInstinct.ProcKey ? true : null);

        f.Cast<ReaversEdge>();
        f.WaitUntil(f.CompletedAt("Reaver's Edge") + 6 + offset);
        f.Cast<Warbound>();

        using var check = new Checks(f);
        foreach (double chance in procs.ChancesOf(AncestralInstinct.ProcKey)) check.Equal(0.4, chance, what: "Ancestral Instinct's chance");
        check.Ratio(multiplier, f.Damage<Warbound>().First().Value / plainWarboundDamage);
    }

    [Theory]
    [InlineData(-0.1, 1.075)]
    [InlineData(0.1, 1.0)]
    public void Harvesters_Toll_Adds_7_5_Percent_Damage_For_10_Seconds(double offset, double multiplier)
    {
        double plainRuptureDamage = PlainHit<Rupture>(), plainWarboundDamage = PlainHit<Warbound>();
        var f = StepFights.Gunde(talents: [HarvestersToll.TalentId]).WithoutDamageSpread();

        f.Cast<Rupture>();
        f.WaitUntil(f.CompletedAt("Rupture") + 10 + offset);
        f.Cast<Warbound>();

        using var check = new Checks(f);
        check.Ratio(1.075, f.Damage<Rupture>().First().Value / plainRuptureDamage);
        check.Ratio(multiplier, f.Damage<Warbound>().First().Value / plainWarboundDamage);
    }

    [Fact]
    public void Exsanguinate_Takes_No_Damage_Multipliers()
    {
        var f = StepFights.Gunde(talents: [HarvestersToll.TalentId, DarkeningHearts.TalentId]).WithoutDamageSpread();

        f.Cast<Rupture>();

        f.Cast<HeartSplitter>();
        double rend = 0.5 * f.Damage<Rupture>().First().Value + f.Damage<HeartSplitter>().First().Value;

        AssertRatio(0.3, f.Damage("Exsanguinate").First().Value / rend);
    }
}
