using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;

namespace FellowshipSim.Tests.Functional;

public class GundeTalents
{
    private static double PlainHit<T>() where T : Ability
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Cast<T>();
        fight.Wait(0.3);
        return fight.Damage<T>().First().Value;
    }

    [Fact]
    public void Deaths_Arc_Resets_Blood_Arc_And_Gives_The_Next_One_100_Percent_Crit()
    {
        var fight = StepFights.Gunde(talents: [DeathsArc.TalentId]);
        var procs = fight.ForceProcs(key => key == DeathsArc.ProcKey ? true : null);

        fight.Cast<BloodArc>();

        Assert.All(procs.ChancesOf(DeathsArc.ProcKey), chance => Assert.Equal(0.3, chance, 1e-9));
        Assert.True(fight.IsReady<BloodArc>());

        fight.Cast<BloodArc>();

        var hits = fight.Damage<BloodArc>();
        Assert.Equal(1.0, hits[1].CritChance - hits[0].CritChance, 1e-9);
    }

    [Fact]
    public void Deaths_Arcs_Crit_Is_Used_Up_By_One_Blood_Arc()
    {
        var fight = StepFights.Gunde(talents: [DeathsArc.TalentId]);
        fight.ForceProcs(key => key == DeathsArc.ProcKey ? true : null);

        fight.Cast<BloodArc>();
        fight.ForceProcs(key => key == DeathsArc.ProcKey ? false : null);

        fight.Cast<BloodArc>();
        fight.Wait(9);
        fight.Cast<BloodArc>();

        var hits = fight.Damage<BloodArc>();
        using var check = new Checks(fight);
        check.Equal(1.0, hits[1].CritChance - hits[0].CritChance);
        check.Equal(0.0, hits[2].CritChance - hits[0].CritChance);
    }

    [Fact]
    public void Ravens_Precision_Explodes_On_Every_Blood_Feather()
    {
        var fight = StepFights.Gunde(talents: [RavensPrecision.TalentId]).WithoutDamageSpread();
        fight.ForceProcs(key => key == Core.Heroes.Gunde.Gunde.FeatherProcKey ? true : null);

        fight.Cast<ReaversEdge>();
        fight.Wait(3.0);

        var explosions = fight.Ticks(RavensPrecision.DamageEffectId);
        Assert.Single(explosions);
        Assert.True(explosions[0].Value > 0);
    }

    [Fact]
    public void Ravens_Precision_Falls_Off_Beyond_5_Enemies()
    {
        double Explosion(int enemies)
        {
            var fight = StepFights.Gunde(enemies: enemies, talents: [RavensPrecision.TalentId]).WithoutDamageSpread();
            fight.ForceProcs(key => key == Core.Heroes.Gunde.Gunde.FeatherProcKey ? true : null);
            fight.Cast<ReaversEdge>();
            fight.Wait(3.0);
            return fight.Ticks(RavensPrecision.DamageEffectId)[0].Value;
        }

        AssertRatio(Math.Sqrt(5.0 / 10.0), Explosion(10) / Explosion(5));
    }

    [Fact]
    public void Grim_Harvest_Resets_Grim_Carve_And_Gives_The_Next_One_100_Percent_Crit()
    {
        var fight = StepFights.Gunde(talents: [GrimHarvest.TalentId]);
        fight.ForceProcs(key => key == GrimHarvest.ProcKey ? false : null);

        fight.Cast<GrimCarve>();
        fight.Wait(1.5);
        fight.ForceProcs(key => key == GrimHarvest.ProcKey ? true : null);
        fight.Cast<HeartSplitter>();

        Assert.True(fight.IsReady<GrimCarve>());

        fight.Cast<GrimCarve>();
        fight.Wait(1.5);

        var spins = fight.Damage<GrimCarve>();
        Assert.Equal(1.0, spins[3].CritChance - spins[0].CritChance, 1e-9);
    }

    [Theory]
    [InlineData("Reaver's Edge")]
    [InlineData("Blood Arc")]
    [InlineData("Heart Splitter")]
    [InlineData("Rupture")]
    public void Grim_Harvest_Rolls_A_6_Percent_Chance_On_Each_Cast(string ability)
    {
        var fight = StepFights.Gunde(talents: [GrimHarvest.TalentId]);
        var procs = fight.ForceProcs(_ => null);

        fight.Cast(ability);

        var chances = procs.ChancesOf(GrimHarvest.ProcKey);
        Assert.Single(chances);
        Assert.Equal(0.06, chances[0], 1e-9);
    }

    [Fact]
    public void Sundered_Flesh_Deals_The_Enemys_Health_After_A_Rend_Tick_When_Rend_Exceeds_It()
    {
        var plainHit = PlainHit<ReaversEdge>();
        StepDriver Fight(int[] talents)
        {
            var fight = StepFights.Gunde(talents: talents).WithoutDamageSpread();
            fight.Enemy.MaxHealth = 1.4 * plainHit;
            fight.Enemy.CurrentHealth = 1.4 * plainHit;
            fight.Cast<ReaversEdge>();
            return fight;
        }

        var sunderedScenario = Fight([SunderedFlesh.TalentId]);
        var plainScenario = Fight([]);

        using var check = new Checks();
        check.Equal(0, sunderedScenario.Damage("Rend").Count, what: "Rend damage at once from the hit");
        var healthAfterHit = sunderedScenario.Enemy.CurrentHealth;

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
        var plainReaverDamage = PlainHit<ReaversEdge>();
        var fight = StepFights.Gunde(talents: [CrimsonStrikes.TalentId]).WithoutDamageSpread();

        fight.Cast<BloodArc>();
        fight.Wait(20);

        fight.Cast<ReaversEdge>();
        fight.Wait(5);
        fight.Cast<ReaversEdge>();

        var hits = fight.Damage<ReaversEdge>();
        using var check = new Checks(fight);
        check.Ratio(1.15, hits[0].Value / plainReaverDamage);
        check.Ratio(1.0, hits[1].Value / plainReaverDamage);
    }

    [Fact]
    public void Crimson_Strikes_Empowers_Every_Spin_Of_Grim_Carve()
    {
        var plainSpinDamage = PlainHit<GrimCarve>();
        var fight = StepFights.Gunde(talents: [CrimsonStrikes.TalentId]).WithoutDamageSpread();

        fight.Cast<BloodArc>();

        fight.Cast<GrimCarve>();
        fight.Wait(1.5);

        Assert.All(fight.Damage<GrimCarve>(), spin => AssertRatio(1.15, spin.Value / plainSpinDamage));
    }

    [Fact]
    public void Crimson_Strikes_Does_Not_Interact_With_Bloodbound_Spirit()
    {
        var plainScenario = StepFights.Gunde().WithoutDamageSpread();
        plainScenario.Set(Hero.SpiritPoints, 100);

        plainScenario.Cast<BloodboundSpirit>();
        plainScenario.Wait(1);
        var plainSpiritDamage = plainScenario.Damage<BloodboundSpirit>().First().Value;
        var plainReaverDamage = PlainHit<ReaversEdge>();

        var crimsonScenario = StepFights.Gunde(talents: [CrimsonStrikes.TalentId]).WithoutDamageSpread();

        crimsonScenario.Cast<BloodArc>();
        crimsonScenario.Set(Hero.SpiritPoints, 100);

        crimsonScenario.Cast<BloodboundSpirit>();
        crimsonScenario.Wait(1);
        crimsonScenario.Cast<ReaversEdge>();
        var crimsonSpiritDamage = crimsonScenario.Damage<BloodboundSpirit>().First().Value;
        var crimsonReaverDamage = crimsonScenario.Damage<ReaversEdge>().First().Value;

        using var check = new Checks(crimsonScenario);
        check.Ratio(1.0, crimsonSpiritDamage / plainSpiritDamage);
        check.Ratio(1.15, crimsonReaverDamage / plainReaverDamage);
    }

    [Fact]
    public void Crimson_Strikes_And_Serrated_Edge_Empower_The_Same_Cast()
    {
        var plainReaverDamage = PlainHit<ReaversEdge>();
        var rend = GundeRend.Added(fight => fight.Cast<BloodArc>(), fight => fight.Cast<ReaversEdge>(), out var fight, [CrimsonStrikes.TalentId]);
        var reaverDamage = fight.Damage<ReaversEdge>().First().Value;

        using var check = new Checks(fight);
        check.Ratio(1.15, reaverDamage / plainReaverDamage);
        check.Ratio(0.7, rend / reaverDamage);
    }

    [Fact]
    public void Deep_Rend_Ticks_10_Percent_Faster_For_10_Percent_More()
    {
        var fight = StepFights.Gunde(talents: [DeepRend.TalentId]).WithoutDamageSpread();

        fight.Cast<Rupture>();
        var applied = 0.5 * fight.Damage<Rupture>().First().Value;
        fight.Wait(32);

        var ticks = fight.Damage("Rend");
        using var check = new Checks(fight);
        check.Equal(11, ticks.Count);
        for (var i = 0; i < Math.Min(11, ticks.Count); i++)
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
        var plainRend = GundeRend.Of(TenStacks);
        var fight = StepFights.Gunde(talents: [DeepRend.TalentId]).WithoutDamageSpread();
        TenStacks(fight);
        var deepRend = GundeRend.Dealt(fight);

        using var check = new Checks(fight);
        check.Equal(11, fight.Damage("Rend").Count);
        check.Ratio(1.0, deepRend / plainRend);
    }

    [Fact]
    public void Slaughter_Counts_Deep_Rends_Extra_Damage()
    {
        var fight = StepFights.Gunde(talents: [DeepRend.TalentId]).WithoutDamageSpread();

        fight.Cast<ReaversEdge>();
        var applied = 0.5 * fight.Damage<ReaversEdge>().First().Value;

        fight.Cast<Slaughter>();
        fight.Wait(3.5);

        AssertRatio(1.6 * 1.1, fight.Ticks(Slaughter.DotEffectId).Sum(tick => tick.Value) / applied);
    }

    [Fact]
    public void Darkening_Hearts_Adds_10_Percent_Damage_And_100_Percent_Crit_Below_30_Percent_Health()
    {
        var plainSplitterDamage = PlainHit<HeartSplitter>();
        double CritChance(double health)
        {
            var fight = StepFights.Gunde(talents: [DarkeningHearts.TalentId]);
            fight.SetHealth(health);
            fight.Cast<HeartSplitter>();
            return fight.Damage<HeartSplitter>()[0].CritChance;
        }

        var darkeningScenario = StepFights.Gunde(talents: [DarkeningHearts.TalentId]).WithoutDamageSpread();

        darkeningScenario.Cast<HeartSplitter>();
        var darkeningSplitterDamage = darkeningScenario.Damage<HeartSplitter>().First().Value;

        using var check = new Checks();
        check.Ratio(1.1, darkeningSplitterDamage / plainSplitterDamage);
        check.Equal(1.0, CritChance(0.2) - CritChance(0.4));
    }

    [Fact]
    public void Rupture_Gives_2_Stacks_Of_Murder_Of_Crows()
    {
        var fight = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        Assert.Equal(0, fight.Stacks(MurderOfCrows.Buff));

        fight.Cast("Rupture");

        Assert.Equal(2, fight.Stacks(MurderOfCrows.Buff));
    }

    [Theory]
    [InlineData("Double Strike")]
    [InlineData("Reaver's Edge")]
    [InlineData("Blood Arc")]
    [InlineData("Grim Carve")]
    [InlineData("Heart Splitter")]
    public void An_Ability_That_Applies_Rend_Uses_A_Stack_And_Always_Triggers_A_Spirit_Refund(string ability)
    {
        var fight = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        fight.FillResources();

        fight.Cast("Rupture");

        fight.Cast(ability);
        fight.Wait(1);

        using var check = new Checks(fight);
        check.Equal(1, fight.Stacks(MurderOfCrows.Buff));
        check.Equal(1, fight.Stacks(Hero.RisingSpirit));
    }

    [Fact]
    public void An_Ability_Uses_A_Stack_Instead_Of_Rolling_For_A_Spirit_Refund()
    {
        var fight = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.FillResources();

        fight.Cast("Rupture");
        fight.Wait(1);
        var rupturesRolls = procs.ChancesOf(Hero.SpiritRefundProc).Count;

        fight.Cast("Double Strike");
        fight.Wait(1);

        using var check = new Checks(fight);
        check.Equal(rupturesRolls, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
        check.Equal(1, fight.Stacks(MurderOfCrows.Buff));
        check.Equal(2, fight.Stacks(Hero.RisingSpirit));
    }

    [Fact]
    public void Two_Stacks_Give_Two_Certain_Spirit_Refunds()
    {
        var fight = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        fight.FillResources();

        fight.Cast("Rupture");

        fight.Cast("Double Strike");
        fight.Cast("Blood Arc");
        fight.Cast("Heart Splitter");
        fight.Wait(1);

        using var check = new Checks(fight);
        check.Equal(0, fight.Stacks(MurderOfCrows.Buff));
        check.Equal(2, fight.Stacks(Hero.RisingSpirit));
    }

    [Theory]
    [InlineData("Jawbreaker")]
    [InlineData("Reign in Blood")]
    public void An_Ability_That_Applies_No_Rend_Uses_No_Stack(string ability)
    {
        var fight = StepFights.Gunde(talents: [MurderOfCrows.TalentId]);
        fight.FillResources();

        fight.Cast("Rupture");

        fight.Cast(ability);
        fight.Wait(1);

        Assert.Equal(2, fight.Stacks(MurderOfCrows.Buff));
    }

    [Fact]
    public void Massacre_Gives_A_Quarter_Percent_Spirit_Per_Rend_Consumed_For_8_Seconds()
    {
        var fight = StepFights.Gunde(enemies: 3, talents: [Massacre.TalentId]);

        fight.Cast<ReaversEdge>();

        fight.Cast<Slaughter>();
        var end = fight.CompletedAt("Slaughter") + 8;

        using var check = new Checks(fight);
        check.Equal(0.0075, fight.Spirit(), 1e-9);
        fight.WaitUntil(end - 0.1);
        check.Equal(0.0075, fight.Spirit(), 1e-9);
        fight.WaitUntil(end + 0.1);
        check.Equal(0.0, fight.Spirit(), 1e-9);
    }

    [Fact]
    public void Slayers_Grin_Takes_0_4_Seconds_Off_Rupture_Per_Feather()
    {
        var fight = StepFights.Gunde(spirit: 0.2, talents: [SlayersGrin.TalentId]);
        var feathers = 0;
        fight.ForceProcs(key => key == Core.Heroes.Gunde.Gunde.FeatherProcKey ? feathers++ < 5 : null);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);

        fight.Cast<Rupture>();
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        fight.Cast<ReaversEdge>();

        var end = fight.CompletedAt("Rupture") + 60 - 2;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<Rupture>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<Rupture>());
    }

    [Fact]
    public void Frenzied_Reign_Adds_25_Percent_To_Rend_During_Reign_In_Blood()
    {
        var fight = StepFights.Gunde(talents: [FrenziedReign.TalentId]);

        fight.Cast<ReignInBlood>();

        fight.Cast<DoubleStrike>();
        var rend = GundeRend.Dealt(fight);

        AssertRatio(1.05, rend / fight.Damage<DoubleStrike>().Sum(hit => hit.Value));
    }

    [Fact]
    public void Heart_Splitter_Under_Every_Rend_Bonus_Applies_185_Percent()
    {
        var rend = GundeRend.Added(fight =>
        {
            fight.Cast<BloodArc>();
            fight.Cast<ReignInBlood>();
        }, fight => fight.Cast<HeartSplitter>(), out var fight, [FrenziedReign.TalentId, SuperiorSerration.TalentId]);

        AssertRatio(1.85, rend / fight.Damage<HeartSplitter>().First().Value);
    }

    [Fact]
    public void Bloodbath_Triples_Reign_In_Blood_Cooldown_Recovery_For_3_Seconds()
    {
        var fight = StepFights.Gunde(talents: [Bloodbath.TalentId]);

        fight.Cast<ReignInBlood>();
        var end = fight.CompletedAt("Reign in Blood") + 90 - 2 * 3;
        fight.Cast<GrimCarve>();

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<ReignInBlood>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<ReignInBlood>());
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
        var fight = Fight(stacks);
        var twoStacksPulses = Fight(2).Ticks(Bloodcraze.DamageEffectId);

        var pulses = fight.Ticks(Bloodcraze.DamageEffectId);
        Assert.Equal(2, pulses.Count);
        using var check = new Checks(fight);
        check.Equal(3.0, pulses[0].Time.TotalSeconds, 0.05);
        check.Equal(6.0, pulses[1].Time.TotalSeconds, 0.05);
        for (var i = 0; i < pulses.Count; i++)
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
            var fight = StepFights.Gunde(enemies: enemies, talents: [Oathshatter.TalentId]).WithoutDamageSpread();
            fight.Cast<HeartSplitter>(crit: true);
            return fight.Damage("Exsanguinate").First(hit => hit.Target != fight.Enemy.Name).Value;
        }

        AssertRatio(Math.Sqrt(10.0 / 12.0), Explosion(13) / Explosion(9));
    }

    [Fact]
    public void Carnage_Takes_1_Second_Off_Four_Cooldowns_Per_Spin_And_Adds_25_Percent_Damage()
    {
        var plainSpinDamage = PlainHit<GrimCarve>();
        var fight = StepFights.Gunde(talents: [Carnage.TalentId]).WithoutDamageSpread();

        fight.Cast<Rupture>();
        var ruptureEnd = fight.CompletedAt("Rupture") + 60 - 3;
        fight.Cast<HeartSplitter>();
        var heartSplitterEnd = fight.CompletedAt("Heart Splitter") + 12 - 3;
        fight.Cast<BloodArc>();
        var bloodArcEnd = fight.CompletedAt("Blood Arc") + 9 - 3;

        fight.Cast<GrimCarve>();
        fight.Wait(1.5);

        using var check = new Checks(fight);
        foreach (var spin in fight.Damage<GrimCarve>()) check.Ratio(1.25, spin.Value / plainSpinDamage, what: $"spin at {spin.Time.TotalSeconds:F3}s");
        fight.WaitUntil(bloodArcEnd - 0.1);
        check.False(fight.IsReady<BloodArc>());
        fight.WaitUntil(bloodArcEnd + 0.1);
        check.True(fight.IsReady<BloodArc>());
        fight.WaitUntil(heartSplitterEnd - 0.1);
        check.False(fight.IsReady<HeartSplitter>());
        fight.WaitUntil(heartSplitterEnd + 0.1);
        check.True(fight.IsReady<HeartSplitter>());
        fight.WaitUntil(ruptureEnd - 0.1);
        check.False(fight.IsReady<Rupture>());
        fight.WaitUntil(ruptureEnd + 0.1);
        check.True(fight.IsReady<Rupture>());
    }

    [Fact]
    public void Superior_Serration_Makes_Serrated_Edge_Add_30_Percent()
    {
        var rend = GundeRend.Added(fight => fight.Cast<BloodArc>(), fight => fight.Cast<ReaversEdge>(), out var fight, [SuperiorSerration.TalentId]);

        AssertRatio(0.8, rend / fight.Damage<ReaversEdge>().First().Value);
    }

    [Theory]
    [InlineData(-0.1, 1.06)]
    [InlineData(0.1, 1.0)]
    public void Ancestral_Instinct_Gives_6_Percent_Main_Stat_For_6_Seconds(double offset, double multiplier)
    {
        var plainWarboundDamage = PlainHit<Warbound>();
        var fight = StepFights.Gunde(talents: [AncestralInstinct.TalentId]).WithoutDamageSpread();
        var procs = fight.ForceProcs(key => key == AncestralInstinct.ProcKey ? true : null);

        fight.Cast<ReaversEdge>();
        fight.WaitUntil(fight.CompletedAt("Reaver's Edge") + 6 + offset);
        fight.Cast<Warbound>();

        using var check = new Checks(fight);
        foreach (var chance in procs.ChancesOf(AncestralInstinct.ProcKey)) check.Equal(0.4, chance, what: "Ancestral Instinct's chance");
        check.Ratio(multiplier, fight.Damage<Warbound>().First().Value / plainWarboundDamage);
    }

    [Theory]
    [InlineData(-0.1, 1.075)]
    [InlineData(0.1, 1.0)]
    public void Harvesters_Toll_Adds_7_5_Percent_Damage_For_10_Seconds(double offset, double multiplier)
    {
        var plainRuptureDamage = PlainHit<Rupture>();
        var plainWarboundDamage = PlainHit<Warbound>();
        var fight = StepFights.Gunde(talents: [HarvestersToll.TalentId]).WithoutDamageSpread();

        fight.Cast<Rupture>();
        fight.WaitUntil(fight.CompletedAt("Rupture") + 10 + offset);
        fight.Cast<Warbound>();

        using var check = new Checks(fight);
        check.Ratio(1.075, fight.Damage<Rupture>().First().Value / plainRuptureDamage);
        check.Ratio(multiplier, fight.Damage<Warbound>().First().Value / plainWarboundDamage);
    }

    [Fact]
    public void Exsanguinate_Takes_No_Damage_Multipliers()
    {
        var fight = StepFights.Gunde(talents: [HarvestersToll.TalentId, DarkeningHearts.TalentId]).WithoutDamageSpread();

        fight.Cast<Rupture>();

        fight.Cast<HeartSplitter>();
        var rend = 0.5 * fight.Damage<Rupture>().First().Value + fight.Damage<HeartSplitter>().First().Value;

        AssertRatio(0.3, fight.Damage("Exsanguinate").First().Value / rend);
    }
}
