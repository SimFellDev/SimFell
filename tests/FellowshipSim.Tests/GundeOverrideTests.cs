using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class GundeOverrideTests
{
    private const string EveryAbility = """
        actions=/attack
        actions+=/jawbreaker
        actions+=/butchers_hook
        actions+=/warbound
        actions+=/reckless_abandon
        actions+=/reign_in_blood
        actions+=/bloodbound_spirit
        actions+=/rupture
        actions+=/owed_in_blood
        actions+=/blood_arc
        actions+=/heart_splitter
        actions+=/slaughter
        actions+=/grim_carve
        actions+=/reavers_edge
        actions+=/double_strike
        """;

    private const int SweepEnemies = 6;

    private const string RendShare = "per_target_accumulated_bleed_damage_to_dot_scaler";

    private static readonly FightOptions FullSpirit = new(StartingSpirit: 100);

    private static readonly int[] EveryTalent = [.. Gunde.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Gunde", PrimaryStat = 1000, Stamina = 500, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) => Fight(1, Build(talents), lines);

    private static StepDriver Fight(int enemies, CharacterBuild build, params EngineOverride[] lines)
    {
        Assert.All(lines.Where(line => line.Kind != OverrideKind.Ability || AbilityFields.Find(line.Value) == null),
            line => Assert.Contains(GundeValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        return new StepDriver(HeroImporter.Import(build, EngineOverrides.Of(lines)), enemyCount: enemies).WithoutDamageSpread();
    }

    private static EngineOverride[] Lines(params EngineOverride?[] lines) => [.. lines.OfType<EngineOverride>()];

    private static EngineOverride? Ability(string record, string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Ability, record, value, number) : null;

    private static EngineOverride? Talent(string record, string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Talent, record, value, number) : null;

    private static EngineOverride? OfHero(string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Hero, "gunde", value, number) : null;

    private static IEnumerable<TunedValue> GundeValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Gunde).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> GundeValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in GundeValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    private static MonteCarloResult Sim(int[] talents, params EngineOverride[] lines)
    {
        var hero = HeroImporter.Import(Build(talents), EngineOverrides.Of(lines));
        return new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility))
            .Run(SimTime.FromSeconds(30), 1, SweepEnemies, degreeOfParallelism: 1, fight: FullSpirit);
    }

    private static void AssertAura(Actor on, StepDriver fight, AuraDef aura, double seconds, int maxStacks)
    {
        var applied = on.Auras.Apply(aura, fight.Now);
        Assert.Equal(seconds, applied.Duration.TotalSeconds);
        Assert.Equal(maxStacks, applied.MaxStacks);
    }

    private static double Hit<T>(StepDriver fight) where T : Ability
    {
        fight.Cast<T>(crit: false);
        fight.Wait(0.2);
        return fight.Damage<T>()[^1].Value;
    }

    private static double Rended(StepDriver fight) => fight.GundeOf().Rend.RawTotal(fight.Enemy);

    [Theory]
    [InlineData(null, 0.5)]
    [InlineData(0.8, 0.8)]
    public void Reavers_Edges_Rend_Share_Of_0_8_In_Place_Of_0_5_Is_The_Share_Of_Its_Damage(double? share, double rended)
    {
        var fight = Fight([], Lines(Ability("reavers_edge", RendShare, share)));
        var hit = Hit<ReaversEdge>(fight);
        Assert.Equal(rended, Rended(fight) / hit, 6);
    }

    [Theory]
    [InlineData(null, null, 10, 3.0)]
    [InlineData(5.0, null, 6, 5.0)]
    [InlineData(null, 45.0, 15, 3.0)]
    [InlineData(4.0, 30.0, 7, 4.0)]
    [InlineData(4.5, null, 6, 4.5)]
    [InlineData(null, 31.5, 10, 3.0)]
    public void Rends_Period_And_Duration_Change_Its_Ticks_And_Leave_Its_Total_As_It_Is(double? period, double? duration, int ticks, double first)
    {
        var fight = Fight([], Lines(Ability("rend", "period", period), Ability("rend", "duration", duration)));
        fight.GundeOf().Rend.Apply(fight.Context, fight.Enemy, 10_000.0);
        Assert.Equal(10_000.0, Rended(fight), 6);
        fight.Wait(60.0);
        var hits = fight.Damage("Rend");
        Assert.Equal(ticks, hits.Count);
        Assert.Equal(first, hits[0].Time.TotalSeconds, 0.04);
        Assert.Equal(10_000.0, hits.Sum(hit => hit.Value), 6);
    }

    [Fact]
    public void Rend_Is_Off_The_Enemy_For_A_Duration_Below_Its_Period()
    {
        var fight = Fight([], Lines(Ability("rend", "duration", 2)));
        fight.GundeOf().Rend.Apply(fight.Context, fight.Enemy, 10_000.0);
        Assert.False(fight.GundeOf().Rend.IsOn(fight.Enemy));
    }

    [Theory]
    [InlineData(null, 11)]
    [InlineData(1.5, 15)]
    public void Deep_Rends_Tick_Rate_Of_1_5_In_Place_Of_1_1_Gives_15_Ticks(double? rate, int ticks)
    {
        var fight = Fight([DeepRend.TalentId], Lines(Talent("deep_rend", "reduced_tick_speed_period_frequency_increase", rate)));
        fight.GundeOf().Rend.Apply(fight.Context, fight.Enemy, 10_000.0);
        fight.Wait(40.0);
        Assert.Equal(ticks, fight.Damage("Rend").Count);
    }

    [Theory]
    [InlineData(null, 150)]
    [InlineData(200.0, 200)]
    [InlineData(100.0, 100)]
    public void Owed_In_Bloods_Maximum_Stacks_Limit_Its_Stacks_And_The_Rend_It_Saves(double? limit, int stacks)
    {
        var fight = Fight([], Lines(Ability("owed_in_blood", "max_stacks", limit)));
        fight.GundeOf().CollectFeathers(fight.Context, 300);
        fight.Wait(1.0);
        Assert.Equal(stacks, fight.Stacks(OwedInBlood.Buff));
        fight.Cast<OwedInBlood>();
        Assert.Equal(stacks * fight.MainStat(), Rended(fight), 3);
        Assert.Equal(0, fight.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(200.0)]
    public void Carrion_Onslaught_Puts_Its_250_Stacks_In_Place_Of_An_Overridden_Maximum(double? limit)
    {
        var build = Build([]);
        build.LegendaryItemIds.Add(CarrionOnslaught.LegsItemId);
        var fight = Fight(1, build, Lines(Ability("owed_in_blood", "max_stacks", limit), Ability("owed_in_blood", "buff_seconds", 40)));
        Assert.Equal(250, Assert.Single(fight.Hero.SituationalAuras, aura => aura.Id == OwedInBlood.Buff.Id).MaxStacks);
        AssertAura(fight.Hero, fight, fight.Ability<OwedInBlood>().Held, 40.0, 250);
    }

    [Theory]
    [InlineData(null, 90.0)]
    [InlineData(30.0, 30.0)]
    public void Owed_In_Bloods_Buff_Seconds_Of_30_In_Place_Of_90_Change_Its_Aura(double? seconds, double duration)
    {
        var fight = Fight([], Lines(Ability("owed_in_blood", "buff_seconds", seconds)));
        AssertAura(fight.Hero, fight, OwedInBlood.Buff, duration, 150);
    }

    [Theory]
    [InlineData(null, 41)]
    [InlineData(0.2, 66)]
    [InlineData(0.0, 83)]
    public void Gundes_Death_Removes_The_Overridden_Share_Of_Owed_In_Blood(double? share, int left)
    {
        var fight = Fight([], Lines(Ability("owed_in_blood", "percentage_of_stacks_to_remove_on_death", share)));
        fight.Remove(OwedInBlood.Buff);
        fight.Apply(OwedInBlood.Buff, stacks: 83);
        fight.Hero.TriggerDied(fight.Context);
        Assert.Equal(left, fight.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(200.0, 1)]
    public void A_Blood_Feather_Explodes_With_Ravens_Precision_Also_With_An_Overridden_Owed_In_Blood(double? limit, int explosions)
    {
        var fight = Fight([RavensPrecision.TalentId], Lines(Ability("owed_in_blood", "max_stacks", limit)));
        fight.Wait(0.1);
        fight.GundeOf().CollectFeathers(fight.Context, 1);
        fight.Wait(1.0);
        Assert.Equal(explosions, fight.Ticks(RavensPrecision.DamageEffectId).Count);
    }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(8.0, 8)]
    [InlineData(0.0, 0)]
    public void Feathers_Per_Spirit_Refund_Of_8_In_Place_Of_5_Are_The_Feathers_Of_A_Refund(double? feathers, int stacks)
    {
        var fight = Fight([], Lines(OfHero("feathers_per_spirit_refund", feathers)));
        fight.Remove(OwedInBlood.Buff);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.Hero.GuaranteedSpiritRefunds.Add(_ => true);
        fight.Cast<ReaversEdge>();
        fight.Wait(1.0);
        Assert.Equal(stacks, fight.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(null, 0.5)]
    [InlineData(2.0, 2.0)]
    public void Feather_Pickup_Seconds_Of_2_In_Place_Of_Half_A_Second_Are_The_Time_To_A_Stack(double? seconds, double pickup)
    {
        var fight = Fight([], Lines(OfHero("feather_pickup_seconds", seconds)));
        fight.Remove(OwedInBlood.Buff);
        fight.GundeOf().CollectFeathers(fight.Context, 1);
        fight.Wait(pickup - 0.1);
        Assert.Equal(0, fight.Stacks(OwedInBlood.Buff));
        fight.Wait(0.2);
        Assert.Equal(1, fight.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(null, 20)]
    [InlineData(5.0, 5)]
    public void Max_Feathers_Alive_Of_5_In_Place_Of_20_Stops_The_Feathers_After_Them(double? limit, int stacks)
    {
        var fight = Fight([], Lines(OfHero("max_feathers_alive", limit)));
        fight.Remove(OwedInBlood.Buff);
        for (var i = 0; i < 30; i++) fight.GundeOf().CollectFeathers(fight.Context, 1);
        fight.Wait(0.6);
        Assert.Equal(stacks, fight.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Balancing_Damage_Aura_Of_2_In_Place_Of_1_Doubles_A_Hit()
    {
        Assert.Equal(2.0, Hit<ReaversEdge>(Fight([], Lines(OfHero("balancing_damage_aura", 2)))) / Hit<ReaversEdge>(Fight([])), 6);
    }

    [Fact]
    public void Base_Health_Of_2767_In_Place_Of_1767_Adds_1000_Health()
    {
        Assert.Equal(1000.0, Fight([], Lines(OfHero("base_health", 2767))).Health() - Fight([]).Health(), 6);
    }

    [Theory]
    [InlineData(false, null, null, 0.7, 8.0)]
    [InlineData(false, 0.4, 5.0, 0.9, 5.0)]
    [InlineData(true, null, null, 0.8, 8.0)]
    [InlineData(true, 0.4, 5.0, 1.0, 5.0)]
    public void Serrated_Edges_Share_And_Seconds_Are_The_Overridden_Ones_And_Superior_Serration_Adds_To_Them(bool superior, double? share,
        double? seconds, double rended, double duration)
    {
        var fight = Fight(superior ? [SuperiorSerration.TalentId] : [],
            Lines(Ability("blood_arc", "serrated_edge_share", share), Ability("blood_arc", "serrated_edge_seconds", seconds)));
        AssertAura(fight.Hero, fight, BloodArc.SerratedEdge, duration, 1);
        var hit = Hit<ReaversEdge>(fight);
        Assert.Equal(rended, Rended(fight) / hit, 6);
    }

    [Theory]
    [InlineData(false, null, null, 0.8, 12.0)]
    [InlineData(false, 0.5, 30.0, 1.0, 30.0)]
    [InlineData(true, null, null, 1.05, 12.0)]
    [InlineData(true, 0.5, 30.0, 1.25, 30.0)]
    public void Reign_In_Bloods_Bonus_And_Duration_Are_The_Overridden_Ones_And_Frenzied_Reign_Adds_To_The_Bonus(bool frenzied, double? bonus,
        double? seconds, double rended, double duration)
    {
        var fight = Fight(frenzied ? [FrenziedReign.TalentId] : [],
            Lines(Ability("reign_in_blood", "bonus_dot_damage", bonus), Ability("reign_in_blood", "duration", seconds)));
        AssertAura(fight.Hero, fight, ReignInBlood.Buff, duration, 1);
        var hit = Hit<ReaversEdge>(fight);
        Assert.Equal(rended, Rended(fight) / hit, 6);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(5.0, 5)]
    public void Grim_Carves_5_Spins_In_Place_Of_3_Are_Its_Hits_On_One_Enemy(double? spins, int hits)
    {
        var fight = Fight([], Lines(Ability("grim_carve", "spins", spins)));
        fight.Cast<GrimCarve>();
        fight.Wait(4.0);
        Assert.Equal(hits, fight.Damage<GrimCarve>().Count);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(4.0, 4)]
    public void Double_Strikes_4_Hits_In_Place_Of_2_Are_Its_Hits(double? each, int hits)
    {
        var fight = Fight([], Lines(Ability("double_strike", "hits", each)));
        fight.Cast<DoubleStrike>();
        Assert.Equal(hits, fight.Damage<DoubleStrike>().Count);
    }

    [Theory]
    [InlineData(null, 0.3)]
    [InlineData(0.6, 0.6)]
    public void Exsanguinates_Share_Of_0_6_In_Place_Of_0_3_Is_The_Share_Of_The_Rend(double? share, double dealt)
    {
        var fight = Fight([], Lines(Ability("heart_splitter", "exsanguinate_share", share)));
        fight.Cast<HeartSplitter>(crit: false);
        Assert.Equal(dealt, Assert.Single(fight.Damage("Exsanguinate")).Value / Rended(fight), 6);
    }

    [Theory]
    [InlineData(null, null, 1.2, 18.0)]
    [InlineData(1.5, 25.0, 1.5, 25.0)]
    public void Open_Wounds_Damage_And_Seconds_Change_Slaughter_And_The_Debuff(double? damage, double? seconds, double multiplier, double duration)
    {
        var lines = Lines(Ability("rupture", "open_wounds_slaughter_damage", damage), Ability("rupture", "open_wounds_seconds", seconds));
        double Slaughtered(bool wounded)
        {
            var fight = Fight([], lines);
            fight.GundeOf().Rend.Apply(fight.Context, fight.Enemy, 10_000.0);
            if (wounded) AssertAura(fight.Enemy, fight, Rupture.OpenWounds, duration, 1);
            fight.Cast<Slaughter>(crit: false);
            fight.Wait(5.0);
            return fight.Ticks(Slaughter.DotEffectId).Sum(tick => tick.Value);
        }
        Assert.Equal(multiplier, Slaughtered(wounded: true) / Slaughtered(wounded: false), 6);
    }

    [Theory]
    [InlineData(null, null, null, 10, 16_000.0, 3.0)]
    [InlineData(6.0, null, 2.0, 20, 20_000.0, 6.0)]
    [InlineData(null, 0.45, null, 6, 16_000.0, 3.0)]
    public void Slaughters_Duration_Period_And_Scaler_Change_Its_Ticks_And_Their_Total(double? duration, double? period, double? scaler, int ticks,
        double total, double seconds)
    {
        var fight = Fight([], Lines(Ability("slaughter", "dot_duration", duration), Ability("slaughter", "dot_period", period),
            Ability("slaughter", "dot_acc_dot_to_new_dot_scaler", scaler)));
        fight.GundeOf().Rend.Apply(fight.Context, fight.Enemy, 10_000.0);
        fight.Cast<Slaughter>(crit: false);
        fight.Wait(8.0);
        var hits = fight.Ticks(Slaughter.DotEffectId);
        Assert.Equal(ticks, hits.Count);
        Assert.Equal(total, hits.Sum(hit => hit.Value), 6);
        AssertAura(fight.Enemy, fight, Slaughter.Dot, seconds, 1);
    }

    [Theory]
    [InlineData(null, null, 5, 1.25)]
    [InlineData(3.0, 1.5, 3, 1.5)]
    public void Bloodbound_Spirits_Pulses_And_Damage_Are_The_Overridden_Ones(double? pulses, double? damage, int hits, double multiplier)
    {
        var fight = Fight([], Lines(Ability("bloodbound_spirit", "pulses", pulses), Ability("bloodbound_spirit", "buff_damage", damage)));
        fight.Set(Hero.SpiritPoints, 100.0);
        fight.Cast<BloodboundSpirit>();
        fight.Wait(8.0);
        Assert.Equal(hits, fight.Damage<BloodboundSpirit>().Count);
        Assert.True(fight.Has(BloodboundSpirit.Buff));
        var buffed = Hit<GrimCarve>(fight);
        fight.Remove(BloodboundSpirit.Buff);
        fight.Wait(20.0);
        Assert.Equal(multiplier, buffed / Hit<GrimCarve>(fight), 6);
    }

    [Theory]
    [InlineData(null, null, 1.0, 16.0)]
    [InlineData(2.0, 24.0, 2.0, 24.0)]
    public void Attacks_Swing_And_Jawbreakers_Cooldown_Are_The_Overridden_Seconds(double? swing, double? cooldown, double attack, double jawbreaker)
    {
        var fight = Fight([], Lines(Ability("attack", "swing_seconds", swing), Ability("jawbreaker", "cooldown", cooldown)));
        Assert.Equal(attack, fight.Ability<Attack>().BaseCooldownSeconds);
        Assert.Equal(jawbreaker, fight.Ability<Jawbreaker>().BaseCooldownSeconds);
    }

    [Theory]
    [InlineData(null, 0.0, 4.0)]
    [InlineData(10.0, 0.0, 10.0)]
    [InlineData(null, 2.0, 6.0)]
    [InlineData(10.0, 2.0, 12.0)]
    public void Reckless_Abandons_Bonus_Seconds_Add_To_Its_Overridden_Duration(double? seconds, double bonus, double duration)
    {
        var fight = Fight([], Lines(Ability("reckless_abandon", "duration", seconds)));
        fight.Ability<RecklessAbandon>().BonusDurationSeconds = bonus;
        fight.Cast<RecklessAbandon>();
        Assert.Equal(duration, fight.Hero.Auras.Get(RecklessAbandon.Buff, fight.Now)!.Duration.TotalSeconds);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(4.0, 4)]
    [InlineData(0.0, 0)]
    public void Murder_Of_Crows_4_Stacks_In_Place_Of_2_Are_The_Stacks_Of_A_Rupture(double? limit, int stacks)
    {
        var fight = Fight([MurderOfCrows.TalentId], Lines(Talent("murder_of_crows", "stacks", limit)));
        fight.Cast<Rupture>();
        Assert.Equal(stacks, fight.Stacks(MurderOfCrows.Buff));
    }

    [Theory]
    [InlineData(null, null, 100, 0.25)]
    [InlineData(40.0, 0.01, 40, 0.4)]
    [InlineData(0.0, null, 0, 0.0)]
    public void Massacres_Stacks_And_Spirit_Are_The_Overridden_Ones(double? limit, double? each, int stacks, double spirit)
    {
        var fight = Fight([Massacre.TalentId], Lines(Talent("massacre", "stacks_to_haste_max_stacks", limit),
            Talent("massacre", "stacks_to_haste_additional_haste_per_stack", each)));
        var before = fight.Spirit();
        fight.GundeOf().Rend.Apply(fight.Context, fight.Enemy, 200.0 * fight.MainStat());
        fight.Cast<Slaughter>();
        Assert.Equal(stacks, fight.Stacks(Massacre.Buff));
        Assert.Equal(spirit, fight.Spirit() - before, 9);
    }

    [Theory]
    [InlineData(null, null, 2, 3.0)]
    [InlineData(4.0, 1.0, 4, 1.0)]
    public void Bloodcrazes_Pulses_And_Period_Are_The_Overridden_Ones(double? pulses, double? period, int hits, double first)
    {
        var fight = Fight([Bloodcraze.TalentId], Lines(Talent("bloodcraze", "pulses", pulses), Talent("bloodcraze", "period", period)));
        fight.Apply(OwedInBlood.Buff, stacks: 10);
        fight.Cast<OwedInBlood>();
        fight.Wait(8.0);
        var found = fight.Ticks(Bloodcraze.DamageEffectId);
        Assert.Equal(hits, found.Count);
        Assert.Equal(first, found[0].Time.TotalSeconds, 0.05);
    }

    [Theory]
    [InlineData(null, null, null, 0.4, 0.06, 6.0)]
    [InlineData(0.7, 1.2, 9.0, 0.7, 0.2, 9.0)]
    public void Ancestral_Instincts_Chance_Strength_And_Duration_Are_The_Overridden_Ones(double? chance, double? strength, double? seconds,
        double rolled, double added, double duration)
    {
        var fight = Fight([AncestralInstinct.TalentId], Lines(Talent("ancestral_instinct", "proc_chance", chance),
            Talent("ancestral_instinct", "strength_multiplier", strength), Talent("ancestral_instinct", "duration", seconds)));
        var procs = fight.ForceProcs(key => key == AncestralInstinct.ProcKey ? false : null);
        fight.Cast<ReaversEdge>();
        Assert.Equal(rolled, Assert.Single(procs.ChancesOf(AncestralInstinct.ProcKey)), 9);
        var before = fight.MainStat();
        AssertAura(fight.Hero, fight, AncestralInstinct.Buff, duration, 1);
        Assert.Equal(1.0 + added, fight.MainStat() / before, 6);
        Assert.True(fight.Hero.Auras.Get(AncestralInstinct.Buff, fight.Now)!.Def.IsProc);
    }

    [Theory]
    [InlineData(null, null, 1.075, 10.0)]
    [InlineData(0.2, 15.0, 1.2, 15.0)]
    public void Harvesters_Tolls_Damage_And_Duration_Are_The_Overridden_Ones(double? scale, double? seconds, double multiplier, double duration)
    {
        var fight = Fight([HarvestersToll.TalentId], Lines(Talent("harvesters_toll", "increased_damage_on_self_damage_scale", scale),
            Talent("harvesters_toll", "increased_damage_on_self_duration", seconds)));
        var plain = Hit<ReaversEdge>(fight);
        fight.Wait(10.0);
        AssertAura(fight.Hero, fight, HarvestersToll.Buff, duration, 1);
        Assert.Equal(multiplier, Hit<ReaversEdge>(fight) / plain, 6);
    }

    [Fact]
    public void The_Durations_Of_Bloodbath_Deaths_Arc_Grim_Harvest_Murder_Of_Crows_And_Bloodcraze_Are_The_Overridden_Ones()
    {
        int[] talents = [Bloodbath.TalentId, DeathsArc.TalentId, GrimHarvest.TalentId, MurderOfCrows.TalentId, Bloodcraze.TalentId];
        var compiled = Fight(talents);
        AssertAura(compiled.Hero, compiled, Bloodbath.Buff, 3.0, 1);
        AssertAura(compiled.Hero, compiled, DeathsArc.Buff, 12.0, 1);
        AssertAura(compiled.Hero, compiled, GrimHarvest.Buff, 8.0, 1);
        AssertAura(compiled.Hero, compiled, MurderOfCrows.Buff, 12.0, 2);
        AssertAura(compiled.Hero, compiled, Bloodcraze.Buff, 6.15, 1);
        var changed = Fight(talents, Lines(Talent("bloodbath", "cooldown_acceleration_duration", 5), Talent("deaths_arc", "empowered_duration", 20),
            Talent("grim_harvest", "duration", 21), Talent("murder_of_crows", "buff_seconds", 22), Talent("bloodcraze", "duration", 9)));
        AssertAura(changed.Hero, changed, Bloodbath.Buff, 5.0, 1);
        AssertAura(changed.Hero, changed, DeathsArc.Buff, 20.0, 1);
        AssertAura(changed.Hero, changed, GrimHarvest.Buff, 21.0, 1);
        AssertAura(changed.Hero, changed, MurderOfCrows.Buff, 22.0, 2);
        AssertAura(changed.Hero, changed, Bloodcraze.Buff, 9.0, 1);
        Assert.True(changed.Hero.Auras.Get(Bloodbath.Buff, changed.Now)!.Def.KeepsOnDeath);
    }

    [Theory]
    [InlineData(null, 3.0)]
    [InlineData(4.0, 5.0)]
    public void Bloodbaths_Recovery_Of_4_In_Place_Of_2_Is_Added_To_The_Rate_Of_Reign_In_Blood(double? recovery, double rate)
    {
        var fight = Fight([Bloodbath.TalentId],
            Lines(Talent("bloodbath", "targeted_aoe_projectile_talent_cooldown_acceleration_additional_cooldown_recovery", recovery)));
        fight.Apply(Bloodbath.Buff);
        Assert.Equal(rate, fight.AccelerationRate<ReignInBlood>(), 9);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Sweeps_Fight_Casts_Every_Ability(bool everyTalent)
    {
        var cast = Sim(everyTalent ? EveryTalent : []).Casts.Select(at => at.Name).ToHashSet();
        var abilities = HeroImporter.Import(Build([])).Abilities.OfType<GundeAbility>().Select(ability => ability.Name).ToList();
        Assert.Equal(15, abilities.Count);
        Assert.Empty(abilities.Except(cast));
    }

    [Theory]
    [MemberData(nameof(GundeValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(GundeValues, found => found.Record.Name == record && found.Slug == slug);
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
