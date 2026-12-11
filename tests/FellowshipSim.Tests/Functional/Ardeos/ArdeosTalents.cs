using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;

namespace FellowshipSim.Tests.Functional;

public class ArdeosTalents
{
    [Theory]
    [InlineData(false, 0.0)]
    [InlineData(false, 0.1)]
    [InlineData(false, 0.2)]
    [InlineData(true, 0.0)]
    [InlineData(true, 0.1)]
    [InlineData(true, 0.2)]
    public void Spamming_Searing_Blaze_Ticks_Every_2_Hasted_Seconds_With_Or_Without_Agonizing_Blaze(bool agonizingBlaze, double haste)
    {
        var f = StepFights.Ardeos(haste: haste, talents: agonizingBlaze ? [AgonizingBlaze.TalentId] : null);

        for (int i = 0; i < 59; i++) f.Cast<SearingBlaze>();

        Assert.Equal((int)Math.Floor(f.Seconds() / 2 * (1 + haste)), f.Ticks(SearingBlazeDot.EffectId).Count);
    }

    [Theory]
    [InlineData(false, 0.0)]
    [InlineData(false, 0.2)]
    [InlineData(true, 0.0)]
    [InlineData(true, 0.2)]
    public void Apocalyptic_Surge_Takes_1_5_Seconds_Off_Apocalypse_Cast(bool apocalypticSurge, double haste)
    {
        var f = StepFights.Ardeos(haste: haste, talents: apocalypticSurge ? [ApocalypticSurge.TalentId] : null);

        f.Cast<Apocalypse>();

        AssertSeconds((apocalypticSurge ? 1.5 : 3.0) / (1 + haste), f.LastCastDuration("Apocalypse"));
    }

    [Fact]
    public void Apocalyptic_Surge_Gives_2_Stacks_For_18_Seconds()
    {
        var f = StepFights.Ardeos(talents: [ApocalypticSurge.TalentId]);

        f.Cast<Apocalypse>();
        double end = f.CompletedAt("Apocalypse") + 18.0;

        Assert.Equal(2, f.Stacks(ApocalypticSurge.Buff));
        f.WaitUntil(end - 0.1);
        Assert.Equal(2, f.Stacks(ApocalypticSurge.Buff));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(ApocalypticSurge.Buff));
    }

    [Fact]
    public void Apocalyptic_Surge_Stacks_Up_To_4()
    {
        var f = StepFights.Ardeos(talents: [ApocalypticSurge.TalentId]);

        f.Cast<Apocalypse>();
        f.ResetCooldown<Apocalypse>();
        f.Cast<Apocalypse>();

        using var check = new Checks(f);
        check.Equal(4, f.Stacks(ApocalypticSurge.Buff));
        f.ResetCooldown<Apocalypse>();
        f.Cast<Apocalypse>();
        check.Equal(4, f.Stacks(ApocalypticSurge.Buff));
    }

    [Fact]
    public void Apocalyptic_Surge_Makes_The_Next_Detonate_Free_For_A_Stack()
    {
        var f = StepFights.Ardeos(talents: [ApocalypticSurge.TalentId]);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);

        f.Cast<Apocalypse>();
        f.Set(Ardeos.Cinders, 0);
        int refundRollsBefore = procs.ChancesOf(Hero.SpiritRefundProc).Count;

        f.Cast<Detonate>();

        using var check = new Checks(f);
        check.Equal(1, f.Stacks(ApocalypticSurge.Buff));
        check.Equal(0, f.Spends("Cinders").Count);
        check.Equal(refundRollsBefore, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls of the free Detonate");

        f.Remove(ApocalypticSurge.Buff);
        f.Set(Ardeos.Cinders, 100);
        f.Cast<Detonate>();
        check.Equal(refundRollsBefore + 1, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls once a Detonate spends");
    }

    [Fact]
    public void Backdraft_Never_Extends_Searing_Blaze_Past_30_Seconds()
    {
        var f = StepFights.Ardeos(talents: [Backdraft.TalentId]);

        f.Cast<SearingBlaze>();

        for (int i = 0; i < 3; i++)
        {
            f.Set(Ardeos.Cinders, 100);
            f.Cast<Detonate>();
        }
        double end = f.CompletedAt("Detonate") + 30.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Searing Blaze"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Searing Blaze"));
    }

    [Theory]
    [InlineData(false, 200.0)]
    [InlineData(true, 400.0)]
    public void Burning_Initiative_Starts_The_Fight_With_2_Burning_Embers(bool burningInitiative, double cinders)
    {
        var f = StepFights.Ardeos(talents: burningInitiative ? [BurningInitiative.TalentId] : null);

        Assert.Equal(cinders, f.Amount(Ardeos.Cinders));
    }

    [Fact]
    public void Burning_Initiative_Gives_No_Spirit_Points()
    {
        var plainScenario = StepFights.Ardeos();
        var burningInitiativeScenario = StepFights.Ardeos(talents: [BurningInitiative.TalentId]);

        Assert.Equal(plainScenario.Amount(Hero.SpiritPoints), burningInitiativeScenario.Amount(Hero.SpiritPoints));
    }

    [Fact]
    public void Cascading_Inferno_Gives_A_Stack_For_Each_Detonate_Up_To_12()
    {
        var f = StepFights.Ardeos(talents: [CascadingInferno.TalentId]);

        f.Cast<SearingBlaze>();

        using var check = new Checks(f);
        for (int cast = 1; cast <= 13; cast++)
        {
            f.Set(Ardeos.Cinders, 100);
            f.Cast<Detonate>();
            check.Equal(Math.Min(cast, 12), f.Stacks(CascadingInferno.Buff), what: $"stacks after Detonate {cast}");
        }
    }

    [Theory]
    [InlineData(3, 1.5)]
    [InlineData(4, 0.0)]
    [InlineData(7, 0.0)]
    public void Cascading_Inferno_Makes_Infernal_Wave_Instant_At_4_Stacks(int stacks, double castTime)
    {
        var f = StepFights.Ardeos(talents: [CascadingInferno.TalentId]);
        f.Apply(CascadingInferno.Buff, stacks: stacks);

        f.Cast<InfernalWave>();

        AssertSeconds(castTime, f.LastCastDuration("Infernal Wave"));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(4, 0)]
    [InlineData(7, 3)]
    public void Cascading_Inferno_Instant_Infernal_Wave_Takes_4_Stacks(int stacks, int stacksLeft)
    {
        var f = StepFights.Ardeos(talents: [CascadingInferno.TalentId]);
        f.Apply(CascadingInferno.Buff, stacks: stacks);

        f.Cast<InfernalWave>();

        Assert.Equal(stacksLeft, f.Stacks(CascadingInferno.Buff));
    }

    [Theory]
    [InlineData(3, 0.0)]
    [InlineData(4, 1.0)]
    public void Cascading_Inferno_Gives_Infernal_Wave_100_Percent_Crit_Chance_At_4_Stacks(int stacks, double critChance)
    {
        var f = StepFights.Ardeos(talents: [CascadingInferno.TalentId]);
        f.Apply(CascadingInferno.Buff, stacks: stacks);

        f.Cast<InfernalWave>();
        f.Wait(1.0);

        Assert.Equal(critChance, f.Damage<InfernalWave>().Single().CritChance, 6);
    }

    [Theory]
    [InlineData(3, 40.0)]
    [InlineData(4, 80.0)]
    public void Cascading_Inferno_Doubles_Infernal_Wave_Cinders_At_4_Stacks(int stacks, double cinders)
    {
        var f = StepFights.Ardeos(talents: [CascadingInferno.TalentId]);
        f.Apply(CascadingInferno.Buff, stacks: stacks);

        f.Cast<InfernalWave>();

        Assert.Equal(cinders, f.Gains("Cinders").Single().Value, 6);
    }

    [Fact]
    public void Crash_And_Burn_Takes_0_05_Seconds_Off_Fire_Ball_For_Each_Searing_Blaze_Tick()
    {
        var f = StepFights.Ardeos(talents: [CrashAndBurn.TalentId]);

        f.Cast<FireBall>();
        f.Cast<SearingBlaze>();
        f.WaitUntil(29.0);
        int ticks = f.Ticks(SearingBlazeDot.EffectId).Count;
        double end = f.CompletedAt("Fire Ball") + 30.0 - 0.05 * ticks;

        f.WaitUntil(end - 0.1);
        Assert.Equal(1, f.Charges<FireBall>());
        f.WaitUntil(end + 0.1);
        Assert.Equal(2, f.Charges<FireBall>());
    }

    [Fact]
    public void Crash_And_Burn_Takes_Fire_Ball_Recharge_Down_In_A_Step_At_Each_Searing_Blaze_Tick()
    {
        var f = StepFights.Ardeos(enemies: 4, talents: [CrashAndBurn.TalentId]);

        f.Cast<Apocalypse>();
        double applied = f.CompletedAt("Apocalypse");
        f.Cast<FireBall>();

        using var check = new Checks(f);
        double previousAfter = f.RechargeRemaining<FireBall>();
        double previousTime = f.Seconds();
        for (int tick = 1; tick <= 4; tick++)
        {
            double tickTime = applied + 2.0 * tick;
            f.WaitUntil(tickTime - 0.05);
            double before = f.RechargeRemaining<FireBall>();
            f.WaitUntil(tickTime + 0.05);
            double after = f.RechargeRemaining<FireBall>();

            check.Seconds(previousAfter - (f.Seconds() - 0.1 - previousTime), before, what: $"nothing but time passing before tick {tick}");
            check.Seconds(before - (4 * 0.05 + 0.1), after, what: $"step at tick {tick}: 4 x 0.05s, and the 0.1s that passed");
            previousAfter = after;
            previousTime = f.Seconds();
        }
    }

    [Theory]
    [InlineData("Searing Blaze", 30.0)]
    [InlineData("Engulfing Flames", 9.0)]
    public void Slow_Burn_Never_Extends_An_Effect_Past_Its_Full_Duration(string effect, double duration)
    {
        var f = StepFights.Ardeos(talents: [SlowBurn.TalentId]);

        f.Cast<FireBall>();
        f.Wait(1.0);
        double ballLanded = f.DirectHits<FireBall>().Single().Time.TotalSeconds;
        double cappingTick = ballLanded + 4.0;
        double castTime = effect == "Engulfing Flames" ? 1.5 : 0.0;
        f.WaitUntil(cappingTick - 0.25 - castTime);

        f.Cast(effect);
        double end = cappingTick + duration + 0.5 * 4;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff(effect));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff(effect));
    }

    [Fact]
    public void Slow_Burn_Extends_By_The_Full_Half_Second_On_A_Partial_Fire_Ball_Tick()
    {
        var f = StepFights.Ardeos(talents: [SlowBurn.TalentId]).WithoutDamageSpread();

        f.Cast<SearingBlaze>();

        f.Cast<FireBall>();
        f.Cast<FireBall>();
        f.Wait(16);

        var burnTicks = f.Ticks(FireBallDot.EffectId);
        double end = f.CompletedAt("Searing Blaze") + 30.0 + 0.5 * burnTicks.Count;

        Assert.Equal(7, burnTicks.Count);
        Assert.True(burnTicks[^1].Value < burnTicks[0].Value);
        f.WaitUntil(end - 0.05);
        Assert.True(f.HasDebuff("Searing Blaze"));
        f.WaitUntil(end + 0.05);
        Assert.False(f.HasDebuff("Searing Blaze"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Firestarter_And_Spontaneous_Combustion_Do_Not_Change_Detonate_Damage(bool firestarter, bool spontaneousCombustion)
    {
        List<StepEvent> DetonateHits(params int[] talents)
        {
            var f = StepFights.Ardeos(talents: talents).WithoutDamageSpread();
            f.ForceProcs(key => key is SpontaneousCombustion.SearingBlazeProcKey or SpontaneousCombustion.EngulfingFlamesProcKey
                ? false : null);

            f.Cast<SearingBlaze>();
            f.Cast<EngulfingFlames>();
            f.Cast<FireBall>();
            f.Wait(1.0);
            f.Set(Ardeos.Cinders, 100);

            f.Cast<Detonate>(crit: false);

            return f.Damage<Detonate>();
        }

        var talents = new List<int>();
        if (firestarter) talents.Add(Firestarter.TalentId);
        if (spontaneousCombustion) talents.Add(SpontaneousCombustion.TalentId);
        var plainHits = DetonateHits();
        var talentHits = DetonateHits([.. talents]);

        using var check = new Checks();
        check.Equal(3, talentHits.Count);
        for (int i = 0; i < Math.Min(plainHits.Count, talentHits.Count); i++)
        {
            check.Ratio(1.0, talentHits[i].Value / plainHits[i].Value, what: $"hit {i + 1}");
            check.Equal(plainHits[i].CritChance, talentHits[i].CritChance, what: $"crit chance of hit {i + 1}");
        }
    }

    [Fact]
    public void Flare_Up_Deals_50_Percent_Of_The_Wave_Hit_To_Enemies_With_Searing_Blaze()
    {
        var f = StepFights.Ardeos(enemies: 4, talents: [FlareUp.TalentId]).WithoutDamageSpread();
        var enemies = f.Enemies();

        f.Cast<SearingBlaze>(target: enemies[1]);
        f.Cast<SearingBlaze>(target: enemies[2]);

        f.Cast<InfernalWave>(target: enemies[0]);
        f.Wait(1.0);
        double waveDamage = f.Damage<InfernalWave>().Single().Value;
        var flares = f.Damage("Flare Up");

        using var check = new Checks(f);
        check.Equal(2, flares.Count);
        check.True(flares.Select(flare => flare.Target).Order().SequenceEqual([enemies[1].Name, enemies[2].Name]));
        foreach (var flare in flares) check.Ratio(0.5, flare.Value / waveDamage, what: flare.Target);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Flare_Up_Hits_The_Waves_Target_When_It_Has_Searing_Blaze(bool searingBlaze, int flareHits)
    {
        var f = StepFights.Ardeos(talents: [FlareUp.TalentId]).WithoutDamageSpread();

        if (searingBlaze) f.Cast<SearingBlaze>();

        f.Cast<InfernalWave>();
        f.Wait(1.0);
        double waveDamage = f.Damage<InfernalWave>().Single().Value;
        var flares = f.Damage("Flare Up");

        using var check = new Checks(f);
        check.Equal(flareHits, flares.Count);
        foreach (var flare in flares)
        {
            check.True(flare.Target == f.Enemy.Name, "the flare is on the wave's target");
            check.Ratio(0.5, flare.Value / waveDamage);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(8)]
    public void Flare_Up_Falls_Off_Past_3_Enemies(int burning)
    {
        var f = StepFights.Ardeos(enemies: burning + 1, talents: [FlareUp.TalentId]).WithoutDamageSpread();
        var enemies = f.Enemies();

        for (int i = 1; i <= burning; i++) f.Cast<SearingBlaze>(target: enemies[i]);

        f.Cast<InfernalWave>(target: enemies[0]);
        f.Wait(1.0);
        double waveDamage = f.Damage<InfernalWave>().Single().Value;
        var flares = f.Damage("Flare Up");
        double share = 0.5 * (burning > 3 ? Math.Sqrt(3.0 / burning) : 1.0);

        using var check = new Checks(f);
        check.Equal(burning, flares.Count);
        foreach (var flare in flares) check.Ratio(share, flare.Value / waveDamage, what: flare.Target);
    }

    [Fact]
    public void Flare_Up_Counts_The_Waves_Burning_Target_In_The_Falloff()
    {
        var f = StepFights.Ardeos(enemies: 4, talents: [FlareUp.TalentId]).WithoutDamageSpread();
        var enemies = f.Enemies();

        foreach (var enemy in enemies) f.Cast<SearingBlaze>(target: enemy);

        f.Cast<InfernalWave>(target: enemies[0]);
        f.Wait(1.0);
        double waveDamage = f.Damage<InfernalWave>().Single().Value;
        var flares = f.Damage("Flare Up");

        using var check = new Checks(f);
        check.Equal(4, flares.Count);
        check.Equal(4, flares.Select(flare => flare.Target).Distinct().Count(), what: "enemies flaring up");
        foreach (var flare in flares) check.Ratio(0.5 * Math.Sqrt(3.0 / 4), flare.Value / waveDamage, what: flare.Target);
    }

    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 7)]
    public void Frog_Squad_Conjures_2_More_Frogs(bool frogSquad, int frogs)
    {
        var f = StepFights.Ardeos(talents: frogSquad ? [FrogSquad.TalentId] : null);
        var procs = f.ForceProcs(_ => null);

        f.Cast<FireFrogs>();

        Assert.Equal(frogs, procs.ChancesOf(FireFrogs.ConjuredProcKey).Count);
    }

    [Theory]
    [InlineData(false, 5 * 3)]
    [InlineData(true, 7 * 4)]
    public void Frog_Squad_Makes_Every_Frog_Leap_One_More_Time(bool frogSquad, int hits)
    {
        var f = StepFights.Ardeos(talents: frogSquad ? [FrogSquad.TalentId] : null);

        f.Cast<FireFrogs>();
        f.Wait(10);

        Assert.Equal(hits, f.Ticks(FireFrogAttack.DamageEffectId).Count);
    }

    [Fact]
    public void Frog_Squad_Makes_Frog_Hits_Deal_20_Percent_More()
    {
        double FirstFrogHit(params int[] talents)
        {
            var f = StepFights.Ardeos(talents: talents).WithoutDamageSpread();

            f.Cast<FireFrogs>();
            f.Wait(10);

            return f.Ticks(FireFrogAttack.DamageEffectId)[0].Value;
        }

        AssertRatio(1.2, FirstFrogHit(FrogSquad.TalentId) / FirstFrogHit());
    }

    [Theory]
    [InlineData(false, 1.0)]
    [InlineData(true, 1.2)]
    public void Frog_Squad_Makes_The_Frogs_Burn_Deal_20_Percent_More(bool frogSquad, double burnShare)
    {
        var f = StepFights.Ardeos(talents: frogSquad ? [FrogSquad.TalentId] : null).WithoutDamageSpread();

        f.HitWith(f.Ability<FireFrogs>().Attack, f.Enemy);
        f.Wait(30);
        double hit = f.Ticks(FireFrogAttack.DamageEffectId).Single().Value;
        double burn = f.Ticks(FireFrogsDot.EffectId).Sum(tick => tick.Value);

        AssertRatio(burnShare, burn / hit);
    }

    [Fact]
    public void Great_Balls_Of_Fire_Makes_Fire_Ball_Deal_50_Percent_More()
    {
        double BallHit(params int[] talents)
        {
            var f = StepFights.Ardeos(talents: talents).WithoutDamageSpread();

            f.Cast<FireBall>();
            f.Wait(1.0);

            return f.DirectHits<FireBall>().Single().Value;
        }

        AssertRatio(1.5, BallHit(GreatBallsOfFire.TalentId) / BallHit());
    }

    [Theory]
    [InlineData(false, 0.2)]
    [InlineData(true, 0.3)]
    public void Great_Balls_Of_Fire_Adds_10_Percent_Of_The_Hit_To_The_Burn(bool greatBallsOfFire, double burnShare)
    {
        var f = StepFights.Ardeos(talents: greatBallsOfFire ? [GreatBallsOfFire.TalentId] : null).WithoutDamageSpread();

        f.Cast<FireBall>();
        f.Wait(20);
        double ballDamage = f.DirectHits<FireBall>().Single().Value;
        double burnDamage = f.Ticks(FireBallDot.EffectId).Sum(tick => tick.Value);

        AssertRatio(burnShare, burnDamage / ballDamage);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void Intensifying_Inferno_Adds_15_Percent_Per_Effect_Counting_Each_Engulfing_Flames(int engulfingFlames, bool searingBlaze)
    {
        double WaveDamage(bool intensifyingInferno)
        {
            var f = StepFights.Ardeos(talents: intensifyingInferno ? [IntensifyingInferno.TalentId] : null).WithoutDamageSpread();

            if (searingBlaze) f.Cast<SearingBlaze>();
            for (int i = 0; i < engulfingFlames; i++) f.Cast<EngulfingFlames>();

            f.Cast<InfernalWave>();
            f.Wait(1.0);

            return f.Damage<InfernalWave>().Single().Value;
        }

        int effects = engulfingFlames + (searingBlaze ? 1 : 0);
        AssertRatio(1 + 0.15 * effects, WaveDamage(intensifyingInferno: true) / WaveDamage(intensifyingInferno: false));
    }

    [Fact]
    public void Reign_Of_Fire_Procs_From_Detonate_At_1_5_Procs_Per_Minute()
    {
        var f = StepFights.Ardeos(talents: [ReignOfFire.TalentId]);
        var procs = f.ForceProcs(key => key == ReignOfFire.ProcKey ? false : null);

        f.Cast<SearingBlaze>();
        f.Set(Ardeos.Cinders, 100);
        f.WaitUntil(10.0);

        f.Cast<Detonate>();

        Assert.Equal(1.5 * f.CompletedAt("Detonate") / 60, procs.ChancesOf(ReignOfFire.ProcKey).Single(), 9);
    }

    [Fact]
    public void Reign_Of_Fire_Grants_A_Fire_Ball_Charge()
    {
        var f = StepFights.Ardeos(talents: [ReignOfFire.TalentId]);
        f.ForceProcs(key => key == ReignOfFire.ProcKey ? true : null);

        f.Cast<SearingBlaze>();
        f.Cast<FireBall>();
        double end = f.CompletedAt("Fire Ball") + 30.0;
        f.Cast<FireBall>();
        f.Set(Ardeos.Cinders, 100);
        Assert.Equal(0, f.Charges<FireBall>());

        f.Cast<Detonate>();

        Assert.Equal(1, f.Charges<FireBall>());
        f.WaitUntil(end - 0.1);
        Assert.Equal(1, f.Charges<FireBall>());
        f.WaitUntil(end + 0.1);
        Assert.Equal(2, f.Charges<FireBall>());
    }

    [Fact]
    public void Reign_Of_Fire_Gives_The_Next_Fire_Ball_200_Percent_Crit_Chance()
    {
        var f = StepFights.Ardeos(talents: [ReignOfFire.TalentId]);
        f.ForceProcs(key => key == ReignOfFire.ProcKey ? true : null);

        f.Cast<SearingBlaze>();
        f.Set(Ardeos.Cinders, 100);
        f.Cast<Detonate>();

        f.Cast<FireBall>();
        f.Cast<FireBall>();
        f.Wait(1.0);
        var balls = f.DirectHits<FireBall>();

        using var check = new Checks(f);
        check.Equal(2, balls.Count);
        check.Equal(2.0, balls[0].CritChance, 6);
        check.Equal(0.0, balls[^1].CritChance, 6);
    }

    [Fact]
    public void Reign_Of_Fire_Lasts_12_Seconds()
    {
        var f = StepFights.Ardeos(talents: [ReignOfFire.TalentId]);
        f.ForceProcs(key => key == ReignOfFire.ProcKey ? true : null);

        f.Cast<SearingBlaze>();
        f.Set(Ardeos.Cinders, 100);
        f.Cast<Detonate>();
        double end = f.CompletedAt("Detonate") + 12.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(ReignOfFire.Buff));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(ReignOfFire.Buff));
    }

    [Fact]
    public void Reign_Of_Fire_Stacks_Up_To_2()
    {
        var f = StepFights.Ardeos(talents: [ReignOfFire.TalentId]);
        f.ForceProcs(key => key == ReignOfFire.ProcKey ? true : null);

        f.Cast<SearingBlaze>();
        f.Set(Ardeos.Cinders, 300);
        f.Cast<Detonate>();
        f.Cast<Detonate>();
        f.Cast<Detonate>();

        using var check = new Checks(f);
        check.Equal(2, f.Stacks(ReignOfFire.Buff));

        f.Cast<FireBall>();

        check.Equal(1, f.Stacks(ReignOfFire.Buff));
    }

    [Fact]
    public void Rolling_Flames_Takes_0_25_Seconds_Off_Engulfing_Flames_For_Each_Searing_Blaze_Tick()
    {
        var f = StepFights.Ardeos(enemies: 4, talents: [RollingFlames.TalentId]);

        f.Cast<Apocalypse>();
        double applied = f.CompletedAt("Apocalypse");
        f.Cast<EngulfingFlames>();

        using var check = new Checks(f);
        double previousAfter = f.RechargeRemaining<EngulfingFlames>();
        double previousTime = f.Seconds();
        for (int tick = 1; tick <= 4; tick++)
        {
            double tickTime = applied + 2.0 * tick;
            f.WaitUntil(tickTime - 0.05);
            double before = f.RechargeRemaining<EngulfingFlames>();
            f.WaitUntil(tickTime + 0.05);
            double after = f.RechargeRemaining<EngulfingFlames>();

            check.Seconds(previousAfter - (f.Seconds() - 0.1 - previousTime), before, what: $"nothing but time passing before tick {tick}");
            check.Seconds(before - (4 * 0.25 + 0.1), after, what: $"step at tick {tick}: 4 x 0.25s, and the 0.1s that passed");
            previousAfter = after;
            previousTime = f.Seconds();
        }
    }

    [Fact]
    public void Rolling_Flames_Takes_1_Second_Off_Engulfing_Flames_For_Each_Infernal_Wave()
    {
        var f = StepFights.Ardeos(talents: [RollingFlames.TalentId]);

        f.Cast<EngulfingFlames>();
        double end = f.CompletedAt("Engulfing Flames") + 20.0 - 1.0;

        f.Cast<InfernalWave>();

        f.WaitUntil(end - 0.1);
        Assert.Equal(1, f.Charges<EngulfingFlames>());
        f.WaitUntil(end + 0.1);
        Assert.Equal(2, f.Charges<EngulfingFlames>());
    }
}
