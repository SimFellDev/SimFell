using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class ArdeosOverrideTests
{
    private const string EveryAbility = """
        actions=/searing_blaze,if=!dot.searing_blaze.ticking
        actions+=/wildfire
        actions+=/pyromania
        actions+=/incinerate
        actions+=/apocalypse
        actions+=/engulfing_flames
        actions+=/fire_ball
        actions+=/fire_frogs
        actions+=/detonate
        actions+=/infernal_wave
        """;

    private const int SweepEnemies = 6;

    private static readonly FightOptions FullSpirit = new(StartingSpirit: 100);

    private static readonly int[] EveryTalent = [.. Ardeos.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Ardeos", PrimaryStat = 1000, Stamina = 500, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) =>
        new(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines)));

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfHero(string value, double amount) => new(OverrideKind.Hero, "ardeos", value, amount);

    private static IEnumerable<TunedValue> ArdeosValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Ardeos).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> ArdeosValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in ArdeosValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    private static MonteCarloResult Sim(int[] talents, params EngineOverride[] lines)
    {
        var hero = HeroImporter.Import(Build(talents), EngineOverrides.Of(lines));
        return new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility))
            .Run(SimTime.FromSeconds(30), 1, SweepEnemies, degreeOfParallelism: 1, fight: FullSpirit);
    }

    [Fact]
    public void Infernal_Waves_Cinders_Of_60_In_Place_Of_40_Are_The_Cinders_Of_A_Cast()
    {
        static double CindersOfACast(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Cast<InfernalWave>();
            return Assert.Single(fight.Gains("Cinders")).Value;
        }
        Assert.Equal(40.0, CindersOfACast());
        Assert.Equal(60.0, CindersOfACast(Ability("infernal_wave", "cinders_gained", 60)));
    }

    [Theory]
    [InlineData(null, 100.0, 2)]
    [InlineData(50.0, 150.0, 4)]
    public void Cinders_Per_Burning_Ember_Changes_Detonates_Cost_And_The_Burning_Embers(double? cinders, double left, int embers)
    {
        var fight = Fight([], cinders is { } amount ? [OfHero("cinders_per_burning_ember", amount)] : []);
        Assert.Equal(embers, fight.ArdeosOf().BurningEmbers);
        fight.Cast<Detonate>();
        Assert.Equal(left, fight.Amount(Ardeos.Cinders));
    }

    [Fact]
    public void Max_Resources_Of_600_In_Place_Of_400_And_Resources_Of_300_In_Place_Of_200_Change_The_Cinders()
    {
        var compiled = Fight([]);
        Assert.Equal(400.0, compiled.Max(Ardeos.Cinders));
        Assert.Equal(200.0, compiled.Amount(Ardeos.Cinders));
        var changed = Fight([], OfHero("max_resources", 600), OfHero("resources", 300));
        Assert.Equal(600.0, changed.Max(Ardeos.Cinders));
        Assert.Equal(300.0, changed.Amount(Ardeos.Cinders));
    }

    [Theory]
    [InlineData(100.0, 400.0)]
    [InlineData(50.0, 300.0)]
    [InlineData(150.0, 400.0)]
    public void Burning_Initiative_Starts_The_Fight_With_2_More_Burning_Embers_Up_To_The_Maximum(double cindersPerEmber, double cinders)
    {
        var fight = Fight([BurningInitiative.TalentId], OfHero("cinders_per_burning_ember", cindersPerEmber));
        Assert.Equal(cinders, fight.Amount(Ardeos.Cinders));
    }

    [Theory]
    [InlineData(null, 7)]
    [InlineData(4.0, 9)]
    public void Frog_Squads_Extra_Frogs_Of_4_In_Place_Of_2_Conjure_9_Frogs(double? extra, int frogs)
    {
        var fight = Fight([FrogSquad.TalentId],
            extra is { } amount ? [Talent("frog_squad", "fire_frog_ability_talent_extra_frogs_num_extra_frogs", amount)] : []);
        var procs = fight.ForceProcs(_ => null);
        fight.Cast<FireFrogs>();
        Assert.Equal(frogs, procs.ChancesOf(FireFrogs.ConjuredProcKey).Count);
    }

    [Theory]
    [InlineData(null, 15)]
    [InlineData(5.0, 25)]
    public void Fire_Frogs_Attacks_Of_5_A_Frog_In_Place_Of_3_Change_The_Hits_Of_5_Frogs(double? attacks, int hits)
    {
        var fight = Fight([], attacks is { } amount ? [Ability("fire_frogs", "base_attacks_per_frog", amount)] : []);
        fight.Cast<FireFrogs>();
        fight.Wait(10.0);
        Assert.Equal(hits, fight.Ticks(FireFrogAttack.DamageEffectId).Count);
    }

    [Theory]
    [InlineData(null, 9.0)]
    [InlineData(15.0, 15.0)]
    public void Wildfires_Buff_Seconds_Of_15_In_Place_Of_9_Change_Its_Aura(double? seconds, double duration)
    {
        var fight = Fight([], seconds is { } amount ? [Ability("wildfire", "buff_seconds", amount)] : []);
        fight.Cast<Wildfire>();
        var start = fight.CompletedAt("Wildfire");
        fight.WaitUntil(start + duration - 0.1);
        Assert.True(fight.Has(Wildfire.Buff));
        fight.WaitUntil(start + duration + 0.1);
        Assert.False(fight.Has(Wildfire.Buff));
    }

    [Theory]
    [InlineData(null, 1.3)]
    [InlineData(2.0, 2.0)]
    public void Wildfires_Tick_Rate_Of_2_In_Place_Of_1_3_Is_The_Rate_Of_Every_Effect(double? multiplier, double rate)
    {
        var fight = Fight([], multiplier is { } amount ? [Ability("wildfire", "tick_rate_multiplier", amount)] : []);
        fight.Cast<Wildfire>();
        Assert.Equal(rate, fight.ArdeosOf().Dots.Rate(fight.Ability<FireBall>().Dot, fight.Now), 12);
    }

    [Fact]
    public void Apocalyptic_Surges_Duration_Of_18_And_4_Stacks_Change_Its_Aura_And_2_Granted_Stacks_A_Cast()
    {
        var compiled = Fight([ApocalypticSurge.TalentId]);
        compiled.Cast<Apocalypse>();
        Assert.Equal(2, compiled.Stacks(ApocalypticSurge.Buff));
        var applied = compiled.Hero.Auras.Apply(ApocalypticSurge.Buff, compiled.Now);
        Assert.Equal(18.0, applied.Duration.TotalSeconds);
        Assert.Equal(4, applied.MaxStacks);

        var changed = Fight([ApocalypticSurge.TalentId], Talent("apocalyptic_surge", "buff_duration", 30),
            Talent("apocalyptic_surge", "max_stacks", 6), Talent("apocalyptic_surge", "stacks_granted", 5));
        changed.Cast<Apocalypse>();
        Assert.Equal(5, changed.Stacks(ApocalypticSurge.Buff));
        applied = changed.Hero.Auras.Apply(ApocalypticSurge.Buff, changed.Now, stacks: 5);
        Assert.Equal(30.0, applied.Duration.TotalSeconds);
        Assert.Equal(6, applied.Stacks);
    }

    [Fact]
    public void Reign_Of_Fires_Duration_Of_12_And_2_Stacks_Change_Its_Aura()
    {
        var compiled = Fight([ReignOfFire.TalentId]);
        var applied = compiled.Hero.Auras.Apply(ReignOfFire.Buff, compiled.Now);
        Assert.Equal(12.0, applied.Duration.TotalSeconds);
        Assert.Equal(2, applied.MaxStacks);

        var changed = Fight([ReignOfFire.TalentId], Talent("reign_of_fire", "max_stacks", 3),
            Talent("reign_of_fire", "placed_projectile_aoe_has_charges_casted_dot_detonate_charge_recovery_proc_buff_duration", 20));
        applied = changed.Hero.Auras.Apply(ReignOfFire.Buff, changed.Now);
        Assert.Equal(20.0, applied.Duration.TotalSeconds);
        Assert.Equal(3, applied.MaxStacks);
        Assert.True(applied.Def.IsProc);
    }

    [Theory]
    [InlineData(null, 3, 0)]
    [InlineData(2.0, 1, 1)]
    public void Cascading_Infernos_Threshold_Of_2_Stacks_In_Place_Of_4_Makes_Infernal_Wave_Instant(double? threshold, int left, int instantCasts)
    {
        var fight = Fight([CascadingInferno.TalentId], threshold is { } amount ? [Talent("cascading_inferno", "stacks_threshold", amount)] : []);
        fight.Apply(CascadingInferno.Buff, stacks: 3);
        fight.Cast<InfernalWave>();
        Assert.Equal(left, fight.Stacks(CascadingInferno.Buff));
        Assert.Equal(instantCasts, fight.LastCastDuration("Infernal Wave") == 0.0 ? 1 : 0);
    }

    public static TheoryData<string, double, double> DotTimes => new()
    {
        { nameof(EngulfingFlamesDot), 1.5, 9.0 },
        { nameof(FireBallDot), 2.0, 12.0 },
        { nameof(FireFrogsDot), 3.0, 12.0 },
        { nameof(IncinerateDot), 3.0, 12.0 },
        { nameof(SearingBlazeDot), 2.0, 30.0 },
    };

    [Theory]
    [MemberData(nameof(DotTimes))]
    public void Each_Effects_Period_And_Duration_Are_The_Overridden_Ones(string record, double period, double duration)
    {
        static DamageOverTime Dot(string record, params EngineOverride[] lines) =>
            Assert.Single(Fight([], lines).ArdeosOf().AllDots, dot => dot.GetType().Name == record);
        var compiled = Dot(record);
        Assert.Equal(period, compiled.BasePeriod);
        Assert.Equal(duration, compiled.Duration);
        var changed = Dot(record, Ability(record, "period_seconds", 2 * period), Ability(record, "duration_seconds", 3 * duration));
        Assert.Equal(2 * period, changed.BasePeriod);
        Assert.Equal(3 * duration, changed.Duration);
    }

    [Theory]
    [InlineData(null, 6, 30.0)]
    [InlineData(1.0, 9, 30.0)]
    public void Engulfing_Flames_Period_Of_1_Second_Gives_9_Ticks_With_The_Same_30_Cinders(double? period, int ticks, double cinders)
    {
        var fight = Fight([], period is { } amount ? [Ability("engulfing_flames_dot", "period_seconds", amount)] : []);
        fight.Set(Ardeos.Cinders, 0.0);
        fight.Cast<EngulfingFlames>();
        fight.Wait(12.0);
        var haste = 1.0 + fight.Haste();
        Assert.Equal(ticks * haste, fight.Ticks(EngulfingFlamesDot.EffectId).Count, 0.999);
        Assert.Equal(cinders, fight.Gains("Cinders").Sum(gain => gain.Value), 1);
    }

    [Fact]
    public void Searing_Blazes_Cinders_Of_30_In_Place_Of_15_And_Refresh_Carryover_Of_0_5_In_Place_Of_0_3_Are_Its_Dots()
    {
        var compiled = Fight([]).Ability<SearingBlaze>().Dot;
        Assert.Equal(1.0, compiled.CindersPerTick, 12);
        Assert.Equal(0.3, compiled.RefreshCarryoverFraction);
        var changed = Fight([], Ability("searing_blaze_dot", "cinders_over_duration", 30), Ability("searing_blaze_dot", "refresh_carryover", 0.5))
            .Ability<SearingBlaze>().Dot;
        Assert.Equal(2.0, changed.CindersPerTick, 12);
        Assert.Equal(0.5, changed.RefreshCarryoverFraction);
    }

    [Theory]
    [InlineData(null, null, 2.2, 5)]
    [InlineData(0.5, 3.0, 2.0, 3)]
    public void Incinerates_Damage_Per_Extra_Stack_And_Stack_Limit_Change_The_Tick_Of_5_Stacks(double? perStack, double? limit, double multiplier, int stacks)
    {
        var lines = new List<EngineOverride>();
        if (perStack is { } damage) lines.Add(Ability("incinerate_dot", "damage_per_extra_stack", damage));
        if (limit is { } most) lines.Add(Ability("incinerate_dot", "stack_limit", most));
        var fight = Fight([], [.. lines]);
        var effect = fight.Ability<Incinerate>().Dot;
        var dot = fight.ArdeosOf().Dots.Apply(fight.Context, effect, fight.Enemy, stacks: 5);
        Assert.Equal(stacks, dot.Stacks);
        Assert.Equal(multiplier, effect.StackMultiplier(dot), 12);
    }

    [Theory]
    [InlineData(null, null, 0.2, 1.0)]
    [InlineData(0.5, 2.0, 0.5, 2.0)]
    public void The_Burns_Shares_Of_A_Fire_Ball_And_A_Frog_Hit_Are_The_Overridden_Ones(double? ball, double? frog, double ballShare, double frogShare)
    {
        var lines = new List<EngineOverride>();
        if (ball is { } ofBall) lines.Add(Ability("fire_ball", "dot_fraction_of_hit", ofBall));
        if (frog is { } ofFrog) lines.Add(Ability("fire_frog_attack", "dot_fraction_of_hit", ofFrog));
        var fight = Fight([], [.. lines]).WithoutDamageSpread();
        fight.HitWith(fight.Ability<FireFrogs>().Attack, fight.Enemy);
        fight.Cast<FireBall>();
        fight.Wait(30.0);
        double Share(int effectId, double hit) => fight.Ticks(effectId).Sum(tick => tick.Value) / hit;
        Assert.Equal(ballShare, Share(FireBallDot.EffectId, fight.DirectHits<FireBall>().Single().Value), 3);
        Assert.Equal(frogShare, Share(FireFrogsDot.EffectId, fight.Ticks(FireFrogAttack.DamageEffectId).Single().Value), 3);
    }

    [Fact]
    public void Detonates_5_Hits_A_Target_In_Place_Of_3_Deal_The_Same_Damage_Together()
    {
        static List<double> Hits(params EngineOverride[] lines)
        {
            var fight = Fight([], lines).WithoutDamageSpread();
            fight.ArdeosOf().Dots.Apply(fight.Context, fight.Ability<SearingBlaze>().Dot, fight.Enemy);
            fight.Cast<Detonate>(crit: false);
            fight.Wait(5.0);
            return [.. fight.Damage<Detonate>().Select(hit => hit.Value)];
        }
        var compiled = Hits();
        var changed = Hits(Ability("detonate", "num_hits_per_target", 5));
        Assert.Equal(3, compiled.Count);
        Assert.Equal(5, changed.Count);
        Assert.Equal(1.0, changed.Sum() / compiled.Sum(), 6);
    }

    [Theory]
    [InlineData(null, null, 3.0, 24.0)]
    [InlineData(2.0, 10.0, 2.0, 10.0)]
    public void Crackling_Infernos_Tick_Period_And_Dot_Duration_Are_Its_Burns(double? tickPeriod, double? dotDuration, double period, double duration)
    {
        var lines = new List<EngineOverride>();
        if (tickPeriod is { } every) lines.Add(Talent("crackling_inferno", "tick_period", every));
        if (dotDuration is { } lasting) lines.Add(Talent("crackling_inferno", "dot_duration", lasting));
        var burn = Assert.Single(Fight([CracklingInferno.TalentId], [.. lines]).ArdeosOf().AllDots, dot => dot.Name == CracklingInferno.TalentName);
        Assert.Equal(period, burn.BasePeriod);
        Assert.Equal(duration, burn.Duration);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Sweeps_Fight_Casts_Every_Ability(bool everyTalent)
    {
        var cast = Sim(everyTalent ? EveryTalent : []).Casts.Select(at => at.Name).ToHashSet();
        string[] abilities =
        [
            Apocalypse.AbilityName, Detonate.AbilityName, EngulfingFlames.AbilityName, FireBall.AbilityName, FireFrogs.AbilityName,
            Incinerate.AbilityName, InfernalWave.AbilityName, Pyromania.AbilityName, SearingBlaze.AbilityName, Wildfire.AbilityName,
        ];
        Assert.Empty(abilities.Except(cast));
    }

    [Theory]
    [MemberData(nameof(ArdeosValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(ArdeosValues, found => found.Record.Name == record && found.Slug == slug);
        var raised = 1.5 * value.Defaults[0];
        var line = new EngineOverride(value.Kind, record, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        Assert.True(value.IsNamedBy(line));
        Assert.True(value.InRange(line.Amount));
        foreach (var talents in new[] { EveryTalent, [] })
        {
            var result = Sim(talents, line);
            Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
        }
    }
}
