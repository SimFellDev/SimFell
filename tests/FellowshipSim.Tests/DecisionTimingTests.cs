using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class DecisionTimingTests
{
    private readonly record struct HastedCastStart(SimTime At, Ability Ability, double Haste);

    private readonly record struct CastStart(SimTime At, Ability Ability);

    private readonly record struct CastTiming(string Name, long Milliseconds);

    private readonly record struct AuraRunOut(SimTime Now, SimTime Clock);

    [Fact]
    public void After_An_Instant_Cast_The_Next_Decision_Is_At_The_Hasted_Global_Cooldown()
    {
        var hero = HeroImporter.Import(Fixture());
        var starts = new List<HastedCastStart>();
        hero.OnCastStarted += (ability, _, now) => starts.Add(new HastedCastStart(now, ability, hero.GetHaste(now)));
        Fight(hero, "actions+=/cold_snap\nactions+=/frost_bolt", seconds: 60);

        var afterInstants = starts.Zip(starts.Skip(1)).Where(p => p.First.Ability is ColdSnap).ToList();
        Assert.NotEmpty(afterInstants);
        foreach (var (cast, next) in afterInstants)
        {
            Assert.Equal(cast.At + SimTime.FromSeconds(hero.GlobalCooldownSeconds / (1.0 + cast.Haste)), next.At);
        }
    }

    [Fact]
    public void An_Action_Whose_Cooldown_Is_Ready_At_T_Casts_At_T()
    {
        var hero = Tester.Create();
        var starts = CastStarts(hero);
        Fight(hero, "actions+=/strike", seconds: 20);
        Assert.Equal([0L, 4250, 8500, 12750, 17000], starts.Select(s => s.At.Milliseconds));
    }

    [Fact]
    public void A_Resource_Threshold_Crossed_At_T_Casts_At_T()
    {
        var hero = Tester.Create();
        var starts = CastStarts(hero);
        Fight(hero, "actions+=/strike,if=focus>=5\nactions+=/gather", seconds: 5);
        Assert.Equal([new CastTiming("Gather", 0L), new CastTiming("Strike", 2345L)], starts.Select(s => new CastTiming(s.Ability.Name, s.At.Milliseconds)));
    }

    [Fact]
    public void A_Remaining_Time_Passing_Its_Threshold_At_T_Casts_At_T()
    {
        var hero = Tester.Create();
        var starts = CastStarts(hero);
        SimTime? markExpires = null;
        hero.Auras.OnGained += (aura, _, _) => { if (aura.Def == Tester.Mark) markExpires = aura.ExpiresAt; };
        Fight(hero, "actions+=/strike,if=buff.mark.up&buff.mark.remains<2\nactions+=/mark", seconds: 6);
        Assert.Equal([new CastTiming("Mark", 0L), new CastTiming("Strike", markExpires!.Value.Milliseconds - 1999)], starts.Select(s => new CastTiming(s.Ability.Name, s.At.Milliseconds)));
    }

    [Fact]
    public void A_Product_Of_Remaining_Times_Passing_Its_Threshold_At_T_Casts_At_T()
    {
        var hero = Tester.Create();
        var starts = CastStarts(hero);
        SimTime? markExpires = null;
        hero.Auras.OnGained += (aura, _, _) => { if (aura.Def == Tester.Mark) markExpires = aura.ExpiresAt; };
        Fight(hero, "actions+=/mark\nactions+=/strike\nactions+=/gather,if=buff.mark.remains*cooldown.strike.remains<4", seconds: 5);

        var strike = starts.Single(s => s.Ability.Name == "Strike").At.Milliseconds;
        var expires = markExpires!.Value.Milliseconds;
        var ready = strike + 4250;
        var expected = strike + 1500;
        while ((expires - expected) / 1000.0 * ((ready - expected) / 1000.0) >= 4) expected++;
        Assert.Equal(expected, starts.Single(s => s.Ability.Name == "Gather").At.Milliseconds);
    }

    [Fact]
    public void An_Aura_Runs_Out_At_Its_Expiry_While_Nothing_Reads_It()
    {
        var hero = Tester.Create();
        SimTime? markExpires = null;
        var runOut = new List<AuraRunOut>();
        hero.Auras.OnGained += (aura, _, _) => { if (aura.Def == Tester.Mark) markExpires = aura.ExpiresAt; };
        hero.Auras.OnRemoved += (aura, now) => { if (aura.Def == Tester.Mark) runOut.Add(new AuraRunOut(now, hero.SimContext!.CurrentTime)); };
        Fight(hero, "actions+=/mark\nactions+=/hold", seconds: 12);
        Assert.Equal([new AuraRunOut(markExpires!.Value, markExpires.Value)], runOut);
    }

    [Fact]
    public void A_Reaction_Delay_Is_Its_Median_At_A_Standard_Normal_Of_Zero()
    {
        Assert.Equal(171, ReactionDelays.Measured.Delay(ReactionHold.Channel, 0.5, 0.25).Milliseconds);
        Assert.Equal(SimTime.Zero, ReactionDelays.Measured.Delay(ReactionHold.GlobalCooldown, 0.9, 0.1));
        Assert.Equal(SimTime.Zero, ReactionDelays.Measured.Delay(ReactionHold.CastTime, 0.9, 0.1));
    }

    [Fact]
    public void With_Reaction_Delays_A_Cast_After_A_Channel_Comes_After_The_Channel_Ends()
    {
        var hero = HeroImporter.Import(Fixture());
        var starts = CastStarts(hero);
        var channelEnds = new List<SimTime>();
        hero.OnChannelEnded += (_, _, now, clipped) => { if (!clipped) channelEnds.Add(now); };
        Fight(hero, "actions+=/freezing_torrent\nactions+=/frost_bolt", seconds: 60, Reacting);

        var ends = channelEnds.Where(end => starts.Any(s => s.At >= end)).ToList();
        Assert.NotEmpty(ends);
        Assert.All(ends, end => Assert.True(starts.First(s => s.At >= end).At > end));
    }

    [Fact]
    public void With_Reaction_Delays_A_Cast_After_An_Instant_Comes_As_The_Global_Cooldown_Ends()
    {
        var hero = HeroImporter.Import(Fixture());
        var starts = new List<HastedCastStart>();
        hero.OnCastStarted += (ability, _, now) => starts.Add(new HastedCastStart(now, ability, hero.GetHaste(now)));
        Fight(hero, "actions+=/cold_snap\nactions+=/frost_bolt", seconds: 60, Reacting);

        var afterInstants = starts.Zip(starts.Skip(1)).Where(p => p.First.Ability is ColdSnap).ToList();
        Assert.NotEmpty(afterInstants);
        Assert.All(afterInstants, p =>
            Assert.Equal(p.First.At + SimTime.FromSeconds(hero.GlobalCooldownSeconds / (1.0 + p.First.Haste)), p.Second.At));
    }

    [Fact]
    public void With_Reaction_Delays_A_Cast_After_A_Cast_Time_Comes_As_It_Completes()
    {
        var hero = Tester.Create();
        var starts = CastStarts(hero);
        Fight(hero, "actions+=/hold\nactions+=/strike", seconds: 12, Reacting);
        Assert.Equal([new CastTiming("Hold", 0L), new CastTiming("Strike", 10000L)], starts.Take(2).Select(s => new CastTiming(s.Ability.Name, s.At.Milliseconds)));
    }

    [Fact]
    public void An_Auto_Attack_Swings_On_Its_Own_Timer_During_The_Global_Cooldown()
    {
        Assert.Equal([0L, 1000, 2000, 3000, 4000], Swings("actions+=/swing\nactions+=/strike\nactions+=/gather\nactions+=/mark"));
    }

    [Fact]
    public void An_Auto_Attack_With_A_Condition_Swings_As_The_Condition_Comes_True_During_The_Global_Cooldown()
    {
        Assert.Equal([2345L, 3345, 4345], Swings("actions+=/swing,if=focus>=5\nactions+=/gather\nactions+=/strike\nactions+=/mark"));
    }

    [Fact]
    public void An_Auto_Attack_Waits_For_A_Cast_To_End()
    {
        Assert.Equal([0L, 10000], Swings("actions+=/swing\nactions+=/hold", seconds: 10.5));
    }

    private static IEnumerable<long> Swings(string apl, double seconds = 5)
    {
        var hero = Tester.Create();
        var starts = CastStarts(hero);
        Fight(hero, apl, seconds);
        return starts.Where(s => s.Ability.Name == "Swing").Select(s => s.At.Milliseconds);
    }

    private static readonly FightOptions Reacting = new(ReactionDelays: true);

    private static List<CastStart> CastStarts(Hero hero)
    {
        var starts = new List<CastStart>();
        hero.OnCastStarted += (ability, _, now) => starts.Add(new CastStart(now, ability));
        return starts;
    }

    private static void Fight(Hero hero, string apl, double seconds, FightOptions? fight = null) =>
        new MonteCarloSimulator(() => hero, AplParser.ParseScript(apl))
            .Run(SimTime.FromSeconds(seconds), iterations: 1, 1, degreeOfParallelism: 1, fight: fight, seeds: FightSeeds.Of(1));

    private static CharacterBuild Fixture() => System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rime_character.json")))!;

    private sealed class Tester : Hero
    {
        public static readonly ResourceDef Focus = new("Focus", Max: 10);
        public static readonly AuraDef Mark = AuraDef.Internal("Mark", 5.555);

        public override MainStat MainStat => MainStat.Intellect;

        public override GameHeroRecord Record => FellowshipSim.Core.Heroes.Rime.Rime.HeroRecord;

        public static Tester Create()
        {
            var hero = new Tester();
            hero.Initialize();
            return hero;
        }

        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];

        public override void Initialize()
        {
            AddResource(Focus);
            Abilities.Add(new TestAbility(this, 1, "Strike", cooldownSeconds: 4.25, (_, _) => { }));
            Abilities.Add(new TestAbility(this, 2, "Gather", cooldownSeconds: 60,
                (ctx, hero) => ctx.Schedule(SimTime.FromSeconds(2.345), c => hero.GainResource(Focus, 5, c), "Gather")));
            Abilities.Add(new TestAbility(this, 3, "Mark", cooldownSeconds: 60, (ctx, hero) => hero.Auras.Apply(Mark, ctx.CurrentTime)));
            Abilities.Add(new TestAbility(this, 4, "Hold", cooldownSeconds: 60, (_, _) => { }, castSeconds: 10));
            Abilities.Add(new TestAbility(this, 5, "Swing", cooldownSeconds: 1, (_, _) => { }, autoAttack: true));
        }

        public override void ResetForIteration() => ResetCombatState();
    }

    private sealed class TestAbility : Ability
    {
        private readonly Action<SimulationContext, Hero> _effect;

        public TestAbility(Hero owner, int id, string name, double cooldownSeconds, Action<SimulationContext, Hero> effect, double castSeconds = 0,
            bool autoAttack = false)
            : base(owner, id, name)
        {
            _effect = effect;
            SetCooldown(cooldownSeconds);
            CastTime = SimTime.FromSeconds(castSeconds);
            IsAutoAttack = IgnoresGcd = autoAttack;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target)
        {
            TriggerCooldown(ctx);
            _effect(ctx, Owner);
        }
    }
}
