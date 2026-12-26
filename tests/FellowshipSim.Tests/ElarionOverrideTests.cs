using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class ElarionOverrideTests
{
    private const string EveryAbility = """
        actions=/shoot
        actions+=/event_horizon
        actions+=/skystriders_grace
        actions+=/lunarlight_mark
        actions+=/skystriders_supremacy
        actions+=/focused_shot,if=focus<70
        actions+=/starfall_volley
        actions+=/heartseeker_barrage
        actions+=/celestial_shot,if=buff.celestial_impetus.up
        actions+=/multishot,if=buff.skystriders_supremacy.up|buff.focused_expanse.up
        actions+=/highwind_arrow
        actions+=/celestial_shot,if=focus>=60
        actions+=/focused_shot
        """;

    private const int SweepEnemies = 6;

    private static readonly FightOptions FullSpirit = new(StartingSpirit: 100);

    private static readonly int[] EveryTalent = [.. Elarion.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Elarion", PrimaryStat = 1000, Stamina = 500, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) => Fight(1, talents, lines);

    private static StepDriver Fight(int enemies, int[] talents, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Contains(ElarionValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        return new(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines)), enemyCount: enemies);
    }

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfHero(string value, double amount) => new(OverrideKind.Hero, "elarion", value, amount);

    private static IEnumerable<TunedValue> ElarionValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Elarion).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> ElarionValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in ElarionValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    private static MonteCarloResult Sim(int[] talents, params EngineOverride[] lines)
    {
        var hero = HeroImporter.Import(Build(talents), EngineOverrides.Of(lines));
        return new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility))
            .Run(SimTime.FromSeconds(30), 1, SweepEnemies, degreeOfParallelism: 1, fight: FullSpirit);
    }

    private static void AssertAura(StepDriver fight, AuraDef aura, double seconds, int maxStacks)
    {
        var applied = fight.Hero.Auras.Apply(aura, fight.Now);
        Assert.Equal(seconds, applied.Duration.TotalSeconds);
        Assert.Equal(maxStacks, applied.MaxStacks);
    }

    [Fact]
    public void Focused_Shots_Focus_Gain_Of_30_In_Place_Of_20_Is_The_Focus_Of_A_Cast()
    {
        static double FocusOfACast(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Set(Elarion.Focus, 0.0);
            fight.Cast<FocusedShot>();
            return Assert.Single(fight.Gains("Focus")).Value;
        }
        Assert.Equal(20.0, FocusOfACast());
        Assert.Equal(30.0, FocusOfACast(Ability("focused_shot", "focus_gain", 30)));
    }

    [Fact]
    public void Max_Resources_Of_150_In_Place_Of_100_And_Resources_Of_120_In_Place_Of_100_Change_The_Focus()
    {
        var compiled = Fight([]);
        Assert.Equal(100.0, compiled.Max(Elarion.Focus));
        Assert.Equal(100.0, compiled.Amount(Elarion.Focus));
        var changed = Fight([], OfHero("max_resources", 150), OfHero("resources", 120));
        Assert.Equal(150.0, changed.Max(Elarion.Focus));
        Assert.Equal(120.0, changed.Amount(Elarion.Focus));
    }

    [Theory]
    [InlineData(null, 5.0)]
    [InlineData(10.0, 10.0)]
    public void Focus_Per_Second_Of_10_In_Place_Of_5_Is_The_Regeneration_Without_Haste(double? perSecond, double rate)
    {
        var fight = Fight([], perSecond is { } amount ? [OfHero("focus_per_second", amount)] : []);
        fight.Set(Elarion.Focus, 0.0);
        fight.Wait(4.0);
        Assert.Equal(4.0 * rate * (1.0 + fight.Haste()), fight.Amount(Elarion.Focus), 1e-9);
    }

    [Theory]
    [InlineData(null, null, null, 5, 2, 2)]
    [InlineData(7.0, 3.0, 4.0, 7, 3, 4)]
    [InlineData(0.0, 0.0, 2.0, 0, 0, 0)]
    public void A_Spirit_Refund_Marks_The_Overridden_Stacks_And_Enemies(double? main, double? nearby, double? enemies, int mainStacks,
        int nearbyStacks, int marked)
    {
        var lines = new List<EngineOverride>();
        if (main is { } ofMain) lines.Add(OfHero("refund_mark_stacks", ofMain));
        if (nearby is { } ofNearby) lines.Add(OfHero("refund_nearby_mark_stacks", ofNearby));
        if (enemies is { } most) lines.Add(OfHero("refund_nearby_enemies", most));
        var fight = Fight(6, [], [.. lines]);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : key == LunarlightSalvo.ProcKey ? false : null);
        fight.Cast<CelestialShot>();
        fight.Wait(0.5);
        Assert.Equal(mainStacks, fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy));
        var others = fight.Enemies().Where(enemy => enemy != fight.Enemy).Select(enemy => fight.Stacks(LunarlightMark.Debuff, on: enemy)).ToList();
        Assert.Equal(marked, others.Count(stacks => stacks > 0));
        Assert.All(others.Where(stacks => stacks > 0), stacks => Assert.Equal(nearbyStacks, stacks));
    }

    [Theory]
    [InlineData(false, null, 2.0, 10)]
    [InlineData(false, 3.0, 3.0, 15)]
    [InlineData(true, null, 2.5, 12)]
    [InlineData(true, 3.0, 3.5, 17)]
    public void Heartseeker_Barrages_Channel_Time_Of_3_In_Place_Of_2_Changes_Its_Arrows_And_Fusillade_Adds_To_It(bool fusillade,
        double? seconds, double channel, int arrows)
    {
        var fight = Fight(fusillade ? [Fusillade.TalentId] : [], seconds is { } amount ? [Ability("heartseeker_barrage", "channel_time", amount)] : []);
        Assert.Equal(channel, fight.Ability<HeartseekerBarrage>().ChannelDuration.TotalSeconds, 9);
        fight.Cast<HeartseekerBarrage>();
        fight.Wait(5.0);
        Assert.Equal(arrows, fight.Damage<HeartseekerBarrage>().Count);
    }

    [Fact]
    public void Fusillades_Extra_Second_In_Place_Of_Half_A_Second_And_Crit_Chance_Of_0_4_In_Place_Of_0_2_Change_The_Barrage()
    {
        var compiled = Fight([Fusillade.TalentId]).Ability<HeartseekerBarrage>();
        Assert.Equal(2.5, compiled.ChannelDuration.TotalSeconds, 9);
        Assert.Equal(0.2, compiled.ArrowCritChance);
        var changed = Fight([Fusillade.TalentId], Talent("fusillade", "crit_chance", 0.4),
            Talent("fusillade", "channeled_multi_projectile_debuff_talent_increased_channel_duration_amount", 1)).Ability<HeartseekerBarrage>();
        Assert.Equal(3.0, changed.ChannelDuration.TotalSeconds, 9);
        Assert.Equal(0.4, changed.ArrowCritChance);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(4.0, 5)]
    public void Highwind_Arrows_4_Ricochets_In_Place_Of_2_Hit_5_Enemies_On_Each_Cast(double? ricochets, int hits)
    {
        var fight = Fight(8, [], ricochets is { } amount ? [Ability("highwind_arrow", "base_ricochets", amount)] : []);
        fight.Cast<HighwindArrow>();
        fight.Wait(1.0);
        Assert.Equal(hits, fight.Damage<HighwindArrow>().Count);
        fight.Cast<HighwindArrow>();
        fight.Wait(1.0);
        Assert.Equal(2 * hits, fight.Damage<HighwindArrow>().Count);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(5.0, 5)]
    public void An_Empowered_Multishots_Minimum_Of_5_Arrows_In_Place_Of_3_Is_Its_Hits_On_One_Enemy(double? minimum, int arrows)
    {
        var fight = Fight([], minimum is { } amount ? [Ability("multishot", "empowered_minimum_arrows", amount)] : []);
        fight.Cast<SkystridersSupremacy>();
        fight.Cast<Multishot>();
        Assert.Equal(arrows, fight.Damage<Multishot>().Count);
    }

    [Theory]
    [InlineData(null, 0.25)]
    [InlineData(0.6, 0.6)]
    public void Lunarlight_Salvos_Chance_Of_0_6_In_Place_Of_0_25_Is_The_Chance_Of_A_Hit(double? chance, double rolled)
    {
        var fight = Fight([], chance is { } amount ? [Ability("lunarlight_salvo", "chance_to_proc", amount)] : []);
        var procs = fight.ForceProcs(key => key == LunarlightSalvo.ProcKey ? false : null);
        fight.Apply(LunarlightMark.Debuff, on: fight.Enemy);
        fight.Cast<CelestialShot>(crit: false);
        fight.Wait(1.0);
        Assert.Equal(rolled, procs.ChancesOf(LunarlightSalvo.ProcKey)[0], 1e-9);
    }

    [Theory]
    [InlineData(null, null, 12, 3)]
    [InlineData(4.0, 6.0, 5, 6)]
    public void Lunarlight_Marks_Extra_Targets_And_Stacks_Applied_Are_The_Overridden_Ones(double? extra, double? applied, int marked, int stacks)
    {
        var lines = new List<EngineOverride>();
        if (extra is { } more) lines.Add(Ability("lunarlight_mark", "extra_targets", more));
        if (applied is { } each) lines.Add(Ability("lunarlight_mark", "stacks_applied", each));
        var fight = Fight(15, [], [.. lines]);
        fight.Cast<LunarlightMark>();
        var held = fight.Enemies().Select(enemy => fight.Stacks(LunarlightMark.Debuff, on: enemy)).Where(count => count > 0).ToList();
        Assert.Equal(marked, held.Count);
        Assert.All(held, count => Assert.Equal(stacks, count));
    }

    [Fact]
    public void Lunarlight_Marks_Duration_Of_15_And_20_Stacks_Change_The_Debuff_Of_An_Enemy()
    {
        var compiled = Fight([]);
        var applied = compiled.Enemy.Auras.Apply(LunarlightMark.Debuff, compiled.Now);
        Assert.Equal(15.0, applied.Duration.TotalSeconds);
        Assert.Equal(20, applied.MaxStacks);
        var changed = Fight([], Ability("lunarlight_mark", "duration", 25), Ability("lunarlight_mark", "max_stacks", 30));
        applied = changed.Enemy.Auras.Apply(LunarlightMark.Debuff, changed.Now);
        Assert.Equal(25.0, applied.Duration.TotalSeconds);
        Assert.Equal(30, applied.MaxStacks);
    }

    [Theory]
    [InlineData(null, null, 0.3, 20.0)]
    [InlineData(0.5, 10.0, 0.5, 10.0)]
    public void Skystriders_Graces_Haste_And_Duration_Are_The_Overridden_Ones(double? increase, double? duration, double haste, double seconds)
    {
        var lines = new List<EngineOverride>();
        if (increase is { } more) lines.Add(Ability("skystriders_grace", "haste_increase", more));
        if (duration is { } lasting) lines.Add(Ability("skystriders_grace", "duration", lasting));
        var fight = Fight([], [.. lines]);
        var before = fight.Haste();
        fight.Cast<SkystridersGrace>();
        var start = fight.CompletedAt("Skystrider's Grace");
        fight.WaitUntil(start + seconds - 0.1);
        Assert.Equal(haste, fight.Haste() - before, 9);
        fight.WaitUntil(start + seconds + 0.1);
        Assert.Equal(before, fight.Haste(), 9);
    }

    [Theory]
    [InlineData(null, 1.2)]
    [InlineData(1.5, 1.5)]
    public void Event_Horizons_Damage_Of_1_5_In_Place_Of_1_2_Multiplies_A_Shot(double? multiplier, double ratio)
    {
        var fight = Fight([], multiplier is { } amount ? [Ability("event_horizon", "buff_damage", amount)] : []).WithoutDamageSpread();
        fight.Cast<FocusedShot>(crit: false);
        fight.Apply(EventHorizon.Buff);
        fight.Cast<FocusedShot>(crit: false);
        fight.Wait(1.0);
        var hits = fight.Damage<FocusedShot>();
        Assert.Equal(ratio, hits[1].Value / hits[0].Value, 6);
    }

    [Fact]
    public void Celestial_Impetus_Of_15_Seconds_2_Stacks_And_3_Marks_Is_The_Overridden_One()
    {
        static int Marks(StepDriver fight)
        {
            fight.ForceProcs(key => key == LunarlightSalvo.ProcKey || key == Hero.SpiritRefundProc ? false : null);
            fight.Cast<CelestialShot>();
            return fight.Stacks(LunarlightMark.Debuff, on: fight.Enemy);
        }
        var compiled = Fight([]);
        AssertAura(compiled, CelestialShot.Impetus, 15.0, 2);
        Assert.Equal(3, Marks(compiled));
        var changed = Fight([], Ability("celestial_shot", "impetus_seconds", 30), Ability("celestial_shot", "impetus_max_stacks", 4),
            Ability("celestial_shot", "impetus_mark_stacks", 5));
        AssertAura(changed, CelestialShot.Impetus, 30.0, 4);
        Assert.Equal(5, Marks(changed));
    }

    [Fact]
    public void Fervent_Supremacys_15_Seconds_And_4_Charges_Are_The_Overridden_Ones()
    {
        static int Charges(StepDriver fight)
        {
            fight.Cast<SkystridersSupremacy>();
            return fight.Stacks(FerventSupremacy.Buff);
        }
        var compiled = Fight([FerventSupremacy.TalentId]);
        Assert.Equal(4, Charges(compiled));
        AssertAura(compiled, FerventSupremacy.Buff, 15.0, 4);
        var changed = Fight([FerventSupremacy.TalentId], Talent("fervent_supremacy", "buff_seconds", 25),
            Talent("fervent_supremacy", "self_buff_for_aoe_projectile_max_stacks", 6));
        Assert.Equal(6, Charges(changed));
        AssertAura(changed, FerventSupremacy.Buff, 25.0, 6);
    }

    [Fact]
    public void Resurgent_Winds_15_Seconds_And_2_Stacks_Are_The_Overridden_Ones_Of_A_Proc()
    {
        AssertAura(Fight([ResurgentWinds.TalentId]), ResurgentWinds.Buff, 15.0, 2);
        var changed = Fight([ResurgentWinds.TalentId], Talent("resurgent_winds", "instant_no_cooldown_proc_duration", 20),
            Talent("resurgent_winds", "max_stacks", 3));
        AssertAura(changed, ResurgentWinds.Buff, 20.0, 3);
        Assert.True(changed.Hero.Auras.Get(ResurgentWinds.Buff, changed.Now)!.Def.IsProc);
    }

    [Fact]
    public void Focused_Expanses_15_Seconds_And_2_Charges_Are_The_Overridden_Ones()
    {
        AssertAura(Fight([FocusedExpanse.TalentId]), FocusedExpanse.Buff, 15.0, 2);
        AssertAura(Fight([FocusedExpanse.TalentId], Talent("focused_expanse", "buff_seconds", 20), Talent("focused_expanse", "max_charges", 5)),
            FocusedExpanse.Buff, 20.0, 5);
    }

    [Fact]
    public void Impending_Heartseekers_15_Seconds_Are_The_Overridden_Ones()
    {
        AssertAura(Fight([ImpendingHeartseeker.TalentId]), ImpendingHeartseeker.Buff, 15.0, 1);
        AssertAura(Fight([ImpendingHeartseeker.TalentId], Talent("impending_heartseeker", "reset_cooldown_and_buff_buff_duration", 20)),
            ImpendingHeartseeker.Buff, 20.0, 1);
    }

    [Theory]
    [InlineData(null, null, 2, 0.02)]
    [InlineData(3.0, 0.05, 3, 0.05)]
    public void Strikers_Aims_Stacks_And_Expertise_Are_The_Overridden_Ones(double? limit, double? added, int stacks, double perStack)
    {
        var lines = new List<EngineOverride>();
        if (limit is { } most) lines.Add(Talent("strikers_aim", "max_stacks", most));
        if (added is { } each) lines.Add(Talent("strikers_aim", "no_bounce_buff_expertise_added", each));
        lines.Add(Ability("highwind_arrow", "base_ricochets", limit is null ? 2 : 6));
        var fight = Fight([StrikersAim.TalentId], [.. lines]);
        var before = fight.Expertise();
        fight.Cast<HighwindArrow>();
        fight.Wait(0.5);
        Assert.Equal(stacks, fight.Stacks(StrikersAim.Buff));
        Assert.Equal(stacks * perStack, fight.Expertise() - before, 9);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(3.0, 3)]
    public void Final_Crescendos_3_Stacks_In_Place_Of_2_Empower_The_Fourth_Highwind_Arrow(double? limit, int stacks)
    {
        var fight = Fight([FinalCrescendo.TalentId],
            limit is { } amount ? [Talent("final_crescendo", "stacks_more_damage_and_bounces_max_stacks", amount)] : []);
        for (var cast = 1; cast <= stacks; cast++)
        {
            fight.ResetCooldown<HighwindArrow>();
            fight.Set(Elarion.Focus, 100.0);
            fight.Cast<HighwindArrow>();
            Assert.Equal(cast, fight.Stacks(FinalCrescendo.Buff));
        }
        fight.ResetCooldown<HighwindArrow>();
        fight.Set(Elarion.Focus, 100.0);
        fight.Cast<HighwindArrow>();
        Assert.Equal(0, fight.Stacks(FinalCrescendo.Buff));
    }

    [Theory]
    [InlineData(null, null, 9)]
    [InlineData(2.0, 12.0, 7)]
    public void Starfall_Volleys_Period_And_Duration_Change_Its_Strikes(double? period, double? duration, int strikes)
    {
        var lines = new List<EngineOverride>();
        if (period is { } every) lines.Add(Ability("starfall_volley", "period", every));
        if (duration is { } lasting) lines.Add(Ability("starfall_volley", "duration", lasting));
        var fight = Fight([], [.. lines]);
        Assert.Equal(0.0, fight.Haste(), 9);
        fight.Cast<StarfallVolley>();
        fight.Wait(15.0);
        Assert.Equal(strikes, fight.Damage<StarfallVolley>().Count);
    }

    [Theory]
    [InlineData(null, 2.4)]
    [InlineData(1.2, 1.2)]
    public void Shoots_Swing_Timer_Of_1_2_In_Place_Of_2_4_Is_Its_Cooldown(double? timer, double seconds)
    {
        var fight = Fight([], timer is { } amount ? [Ability("shoot", "swing_timer", amount)] : []);
        Assert.Equal(seconds, fight.Ability<Shoot>().BaseCooldownSeconds);
    }

    [Theory]
    [InlineData(null, 2.2)]
    [InlineData(2.0, 3.0)]
    public void Skylit_Graces_Acceleration_Of_2_In_Place_Of_1_2_Is_The_Rate_Of_Skystriders_Grace(double? acceleration, double rate)
    {
        var fight = Fight([SkylitGrace.TalentId], acceleration is { } amount ? [Talent("skylit_grace", "acceleration", amount)] : []);
        fight.Cast<StarfallVolley>();
        Assert.Equal(rate, fight.AccelerationRate<SkystridersGrace>(), 9);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Sweeps_Fight_Casts_Every_Ability(bool everyTalent)
    {
        var cast = Sim(everyTalent ? EveryTalent : []).Casts.Select(at => at.Name).ToHashSet();
        string[] abilities =
        [
            CelestialShot.AbilityName, EventHorizon.AbilityName, FocusedShot.AbilityName, HeartseekerBarrage.AbilityName,
            HighwindArrow.AbilityName, LunarlightMark.AbilityName, Multishot.AbilityName, Shoot.AbilityName, SkystridersGrace.AbilityName,
            SkystridersSupremacy.AbilityName, StarfallVolley.AbilityName,
        ];
        Assert.Empty(abilities.Except(cast));
    }

    [Theory]
    [MemberData(nameof(ElarionValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(ElarionValues, found => found.Record.Name == record && found.Slug == slug);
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
