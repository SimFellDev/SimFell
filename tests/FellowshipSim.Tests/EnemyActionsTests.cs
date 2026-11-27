using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>An enemy's casts of a hand-made creature's slots (<see cref="EnemyActions"/>): timers, priority, padding, interrupts, targets and hits.</summary>
public class EnemyActionsTests
{
    private const string Phase = EnemyActions.DefaultCombatPhase;

    private static readonly DifficultyLevel Level47 = DifficultyScaling.WithDifficulty(47)!;

    /// <summary>A hit of coefficient × Strength 120 with preset FlatTrue: no spread, no difficulty scale, no roll.</summary>
    private static CreatureAbilityHit FlatHit(double coefficient = 1, double? period = null, double? duration = null, int? stacks = null) =>
        new() { EffectId = 1, Name = "Hit", Coefficient = coefficient, Attribute = CreatureAttribute.Strength, School = DamageSchool.Physical,
            CalculationPreset = "FlatTrue", Period = period, Duration = duration, MaxStacks = stacks };

    private static readonly CreatureTargetRule ThreatRule = new() { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.Threat };

    private static CreatureAbilitySlot Slot(int id, SlotTimer cooldown, int priority = 1, SlotTimer initial = default, double castTime = 0,
        CreatureTargetRule? target = null, IReadOnlyList<CreatureAbilityHit>? hits = null) => new()
    {
        AbilityId = id, AbilityName = $"Ability {id}", PhaseTag = Phase, PhaseName = "Default Combat", Priority = priority,
        Cooldown = cooldown, InitialCooldown = initial, CastTime = castTime, Target = target ?? ThreatRule, Hits = hits ?? [FlatHit()],
    };

    private static CodexCreature Creature(params CreatureAbilitySlot[] slots) =>
        new(9001, "Test Creature", null, 1000, 0, 0, 120, 120, 120, 0, 0, [], [], [], () => slots);

    private static readonly PartyMemberSpec[] Standard =
    [
        new("Healy", Role.Healer, "Vigour", 450, 300), new("Elly", Role.Dps, "Elarion", 450, 300), new("Mara", Role.Dps, "Mara", 450, 300),
    ];

    /// <summary>A fight of <paramref name="hero"/> with the party of <paramref name="party"/> and one enemy of <paramref name="creature"/>, health stopping at 1.</summary>
    private static (SimulationContext Ctx, EnemyTarget Enemy, List<(double At, int Ability, PartyMember[] Members)> Casts) Fight(
        CodexCreature creature, string hero = "Helena", IEnumerable<PartyMemberSpec>? party = null, DifficultyLevel? level = null,
        EnemyAbilityTuning? tuning = null, int seed = 1, Action<SimulationContext, EnemyTarget>? before = null)
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = hero, Stamina = 500 })) { Deaths = false };
        ctx.SeedRolls(seed);
        if (tuning != null) ctx.EnemyTuning = tuning;
        ctx.MakeParty(party ?? []);
        var enemy = ctx.AddEnemy(1, 1, "Test");
        var casts = new List<(double, int, PartyMember[])>();
        enemy.SlotCast += (c, _, slot, members) => casts.Add((c.CurrentTime.TotalSeconds, slot.AbilityId, [.. members]));
        ctx.Player.CurrentTarget = enemy;
        before?.Invoke(ctx, enemy);
        ctx.StartEnemyActions(enemy, creature, level ?? Level47);
        return (ctx, enemy, casts);
    }

    private static void Run(SimulationContext ctx, double seconds) => ctx.RunUntil(SimTime.FromSeconds(seconds));

    [Fact]
    public void The_First_Cast_Comes_After_The_Initial_Cooldown_And_Each_Next_A_Fixed_Cooldown_Later()
    {
        var (ctx, _, casts) = Fight(Creature(Slot(10, SlotTimer.Of(10), initial: SlotTimer.Of(5))));
        Run(ctx, 40);
        Assert.Equal([5.0, 15.0, 25.0, 35.0], casts.Select(c => c.At));
    }

    [Fact]
    public void A_Slot_With_No_Initial_Cooldown_Casts_At_Once()
    {
        var (ctx, _, casts) = Fight(Creature(Slot(10, SlotTimer.Of(3))));
        Run(ctx, 10);
        Assert.Equal([0.0, 3.0, 6.0, 9.0], casts.Select(c => c.At));
    }

    [Fact]
    public void A_Ranged_Cooldown_Is_A_Uniform_Roll_In_Its_Range()
    {
        var (ctx, _, casts) = Fight(Creature(Slot(10, SlotTimer.Between(4, 8))));
        Run(ctx, 6000);
        var gaps = casts.Zip(casts.Skip(1), (a, b) => b.At - a.At).ToList();
        Assert.True(gaps.Count > 900);
        Assert.InRange(gaps.Min(), 4.0, 4.1);
        Assert.InRange(gaps.Max(), 7.9, 8.0);
        Assert.InRange(gaps.Average(), 5.9, 6.1);
    }

    [Fact]
    public void The_Cooldown_Starts_At_The_Cast_End()
    {
        var (ctx, _, casts) = Fight(Creature(Slot(10, SlotTimer.Of(10), castTime: 2)));
        Run(ctx, 30);
        // Casts begin at 0, 12, 24: a cast of 2 s, then the 10 s cooldown from its end.
        Assert.Equal([0.0, 12.0, 24.0], casts.Select(c => c.At));
    }

    [Fact]
    public void Of_Two_Ready_Slots_The_Higher_Priority_Casts_First()
    {
        var (ctx, _, casts) = Fight(Creature(Slot(10, SlotTimer.Of(20), priority: 1, castTime: 1), Slot(20, SlotTimer.Of(20), priority: 3, castTime: 1)));
        Run(ctx, 5);
        Assert.Equal([(0.0, 20), (1.0, 10)], casts.Select(c => (c.At, c.Ability)));
    }

    [Fact]
    public void Of_Two_Ready_Slots_Of_One_Priority_The_One_Ready_First_Casts_First()
    {
        var hold = Slot(30, SlotTimer.Of(60), priority: 2, castTime: 2);
        var late = Slot(10, SlotTimer.Of(60), priority: 1, initial: SlotTimer.Of(1));
        var early = Slot(20, SlotTimer.Of(60), priority: 1, initial: SlotTimer.Of(0.5));
        var (ctx, _, casts) = Fight(Creature(hold, late, early));
        Run(ctx, 5);
        Assert.Equal([(0.0, 30), (2.0, 20), (2.0, 10)], casts.Select(c => (c.At, c.Ability)));
    }

    [Fact]
    public void A_Slot_Waits_Out_The_Padding_Of_Another_And_An_Auto_Attack_Does_Not()
    {
        var auto = Slot(1, SlotTimer.Of(1.5), priority: 0) with { AutoAttack = true };
        var big = Slot(20, SlotTimer.Of(60), priority: 3, castTime: 1) with { Padding = SlotTimer.Of(4) };
        var small = Slot(10, SlotTimer.Of(60), priority: 2, initial: SlotTimer.Of(2));
        var (ctx, _, casts) = Fight(Creature(auto, big, small));
        Run(ctx, 10);
        // The big cast holds the auto attack until its end at 1 s; its padding holds the small slot (ready at 2 s) until 5 s.
        Assert.Equal(5.0, casts.Single(c => c.Ability == 10).At);
        Assert.Equal([1.0, 2.5, 4.0, 5.5, 7.0, 8.5, 10.0], casts.Where(c => c.Ability == 1).Select(c => c.At));
    }

    [Fact]
    public void An_Abilitys_End_Delay_Holds_The_Auto_Attack_And_Every_Other_Slot()
    {
        var auto = Slot(1, SlotTimer.Of(1.5), priority: 0) with { AutoAttack = true };
        var big = Slot(20, SlotTimer.Of(60), priority: 3, castTime: 1);
        var small = Slot(10, SlotTimer.Of(60), priority: 2, initial: SlotTimer.Of(1.5));
        var tuning = new EnemyAbilityTuning(endDelays: new Dictionary<int, double> { [20] = 2 });
        var (ctx, _, casts) = Fight(Creature(auto, big, small), tuning: tuning);
        Run(ctx, 8);
        // The big cast ends at 1 s and stays active 2 s: the small slot (ready at 1.5 s) and the auto attack wait until 3 s.
        Assert.Equal(3.0, casts.Single(c => c.Ability == 10).At);
        Assert.Equal([3.0, 4.5, 6.0, 7.5], casts.Where(c => c.Ability == 1).Select(c => c.At));
        // With no end delay the auto attack casts at the big cast's end.
        (ctx, _, casts) = Fight(Creature(auto, big, small), tuning: new EnemyAbilityTuning());
        Run(ctx, 2);
        Assert.Equal([1.0], casts.Where(c => c.Ability == 1).Select(c => c.At));
    }

    [Fact]
    public void An_Auto_Attacks_Cooldown_Is_Divided_By_The_Enemys_Attack_Speed_As_It_Starts()
    {
        var auto = Slot(1, SlotTimer.Of(2.5), priority: 0) with { AutoAttack = true };
        var (ctx, _, casts) = Fight(Creature(auto), before: (c, enemy) => enemy.Auras.Apply(FellowshipSim.Core.Customization.WeaponAbilities.AlzeracsShackle.Slow, c.CurrentTime));
        Run(ctx, 22);
        // Slow's attack speed 0.6 for 15 s: each 2.5 / 0.6 s; the cooldown started at 16.67 s, after Slow, is 2.5 s.
        Assert.Equal([0.0, 4.17, 8.33, 12.5, 16.67, 19.17, 21.67], casts.Select(c => Math.Round(c.At, 2)));
    }

    [Fact]
    public void A_Creature_With_The_Crowd_Control_Immune_Passive_Is_Immune_To_Crowd_Control()
    {
        // Passive 142 (GE_CCImmune): Raging Ice Elemental 160, Ancient Koros 169, Cithrel 170; Blade of Cithrel 166 has none.
        bool Immune(int creature) => new EnemyTarget(1, 1, "Test") { Creature = GameCreatures.ById(creature) }.CrowdControlImmune;
        Assert.True(Immune(160));
        Assert.True(Immune(169));
        Assert.True(Immune(170));
        Assert.False(Immune(166));
        Assert.False(new EnemyTarget(1, 1, "Test").CrowdControlImmune);
    }

    [Fact]
    public void A_Slot_Unlocked_Above_The_Difficulty_Does_Not_Cast()
    {
        var creature = Creature(Slot(10, SlotTimer.Of(5)) with { DifficultyUnlocked = 19 });
        var (low, _, lowCasts) = Fight(creature, level: DifficultyScaling.WithDifficulty(1));
        Run(low, 20);
        Assert.Empty(lowCasts);
        var (high, _, highCasts) = Fight(creature, level: DifficultyScaling.WithDifficulty(21));
        Run(high, 20);
        Assert.Equal(5, highCasts.Count);
    }

    [Fact]
    public void An_Interrupted_Cast_Is_Cast_Again_After_Its_Interrupt_Cooldown()
    {
        var slot = Slot(10, SlotTimer.Of(30), castTime: 2) with { CastInterruptible = true, InterruptCooldown = SlotTimer.Of(6) };
        var (ctx, enemy, casts) = Fight(Creature(slot));
        Run(ctx, 1);
        Assert.True(enemy.CastInterruptible);
        Assert.True(ctx.Interrupt(enemy));
        Run(ctx, 10);
        Assert.Equal([0.0, 7.0], casts.Select(c => c.At));
        // The cast at 7 s completes: no hit before, one at 9 s.
        Assert.Equal(1, ctx.HeroMember.DamageHistory.Count);
    }

    [Fact]
    public void A_Cast_Of_An_Ability_Not_Interruptible_Is_Not_Interrupted()
    {
        var slot = Slot(10, SlotTimer.Of(30), castTime: 2) with { CastInterruptible = false, InterruptCooldown = SlotTimer.Of(6) };
        var (ctx, enemy, _) = Fight(Creature(slot));
        Run(ctx, 1);
        Assert.True(enemy.IsCasting);
        Assert.False(ctx.Interrupt(enemy));
        Run(ctx, 3);
        Assert.Equal(1, ctx.HeroMember.DamageHistory.Count);
    }

    [Fact]
    public void A_Cast_The_Partys_Crowd_Control_Stops_Is_Cast_Again_After_Its_Cc_Cooldown()
    {
        // A 2 s cast, not interruptible, its cooldown 30 s, its interrupt cooldown 6 s and its CC cooldown 3 s; every cast stopped
        // by crowd control 0.5 s in.
        var slot = Slot(10, SlotTimer.Of(30), castTime: 2) with { CastInterruptible = false, InterruptCooldown = SlotTimer.Of(6), CcCooldown = SlotTimer.Of(3) };
        var tuning = new EnemyAbilityTuning(crowdControlStops: new Dictionary<int, (double, double)> { [10] = (1.0, 0.5) });
        var stops = new List<(double At, bool CrowdControl)>();
        var (ctx, _, casts) = Fight(Creature(slot), tuning: tuning, before: (_, e) => e.CastChanged += (c, t) =>
        {
            if (!t.IsCasting && c.CurrentTime < t.CastEnd) stops.Add((c.CurrentTime.TotalSeconds, t.CastStoppedByCrowdControl));
        });
        Run(ctx, 8);
        // Begun at 0, stopped at 0.5, cast again 3 s later at 3.5, stopped at 4.0, and at 7.0.
        Assert.Equal([0.0, 3.5, 7.0], casts.Select(c => c.At));
        Assert.Equal([(0.5, true), (4.0, true), (7.5, true)], stops);
        Assert.Equal(0, ctx.HeroMember.DamageHistory.Count);
        // A slot with no CC cooldown waits the default 9 s.
        var bare = Slot(10, SlotTimer.Of(30), castTime: 2) with { CastInterruptible = false };
        (ctx, _, casts) = Fight(Creature(bare), tuning: tuning);
        Run(ctx, 12);
        Assert.Equal([0.0, 9.5], casts.Select(c => c.At));
    }

    [Fact]
    public void A_Crowd_Control_Stop_Past_The_Cast_Stops_The_Channel_And_Its_Ticks()
    {
        // A 1 s cast, then a 3 s channel ticking each 0.5 s (6 ticks); every cast stopped by crowd control 2.2 s from its start.
        var slot = Slot(10, SlotTimer.Of(30), castTime: 1) with { ChannelTime = 3, ChannelTick = 0.5, CcCooldown = SlotTimer.Of(3) };
        var tuning = new EnemyAbilityTuning(crowdControlStops: new Dictionary<int, (double, double)> { [10] = (1.0, 2.2) });
        var (ctx, _, casts) = Fight(Creature(slot), tuning: tuning);
        Run(ctx, 10);
        // Ticks at 1.5 and 2.0 s, none after the stop; the cooldown its cast's end started (30 s) holds the next cast.
        Assert.Equal(2, ctx.HeroMember.DamageHistory.Count);
        Assert.Equal([0.0], casts.Select(c => c.At));
        // With no stop all 6 ticks land.
        (ctx, _, _) = Fight(Creature(slot), tuning: new EnemyAbilityTuning());
        Run(ctx, 10);
        Assert.Equal(6, ctx.HeroMember.DamageHistory.Count);
    }

    [Fact]
    public void An_Interrupt_Of_A_Slot_With_No_Interrupt_Cooldown_Holds_It_4_Seconds()
    {
        var slot = Slot(10, SlotTimer.Of(0), castTime: 2) with { CastInterruptible = true };
        var (ctx, enemy, casts) = Fight(Creature(slot));
        Run(ctx, 1);
        ctx.Interrupt(enemy);
        Run(ctx, 6);
        Assert.Equal([0.0, 5.0], casts.Select(c => c.At));
    }

    [Fact]
    public void A_Stop_Share_Of_Half_Stops_Half_Of_1000_Casts()
    {
        var slot = Slot(10, SlotTimer.Of(1), castTime: 2) with { CastInterruptible = true, InterruptCooldown = SlotTimer.Of(1) };
        var tuning = new EnemyAbilityTuning(stops: new Dictionary<int, (double, double)> { [10] = (0.5, 1.0) });
        var (ctx, _, casts) = Fight(Creature(slot), tuning: tuning);
        int hits = 0;
        ctx.HeroMember.DamageTaken += (_, _, _, _) => hits++;
        // A completed cast takes 3 s to the next (2 s cast, 1 s cooldown), a stopped one 2 s (1 s in, 1 s interrupt cooldown).
        while (casts.Count < 1001) Run(ctx, ctx.CurrentTime.TotalSeconds + 1);
        int stopped = 1000 - hits;
        Assert.InRange(stopped, 450, 550);
    }

    private static Dictionary<string, int> Members(List<(double At, int Ability, PartyMember[] Members)> casts) =>
        casts.SelectMany(c => c.Members).GroupBy(NameOf).ToDictionary(g => g.Key, g => g.Count());

    // The hero's member has the imported hero's empty name.
    private static string NameOf(PartyMember member) => member.IsHero ? "Helena" : member.Spec.Name;

    private static Dictionary<string, int> RuleMembers(CreatureTargetRule rule, string hero = "Helena", Action<SimulationContext>? setup = null, bool area = false)
    {
        var slot = Slot(10, SlotTimer.Of(1), target: rule) with { Area = area };
        var (ctx, _, casts) = Fight(Creature(slot), hero, Standard, before: (c, _) => setup?.Invoke(c));
        Run(ctx, 999.5);
        Assert.Equal(1000, casts.Count);
        return Members(casts);
    }

    [Fact]
    public void The_Threat_Rule_Hits_The_Threat_Target()
    {
        var members = RuleMembers(ThreatRule);
        Assert.Equal(1000, members["Helena"]);
        Assert.Single(members);
    }

    [Fact]
    public void A_Rule_Preferring_No_Highest_Threat_Hits_A_Random_Other_Member()
    {
        var members = RuleMembers(ThreatRule with { ThreatMode = CreatureThreatMode.RandomPreferNonHighestThreat });
        Assert.False(members.ContainsKey("Helena"));
        foreach (var name in new[] { "Healy", "Elly", "Mara" }) Assert.InRange(members[name], 290, 380);
    }

    [Fact]
    public void A_Random_Set_Hits_From_Its_Least_To_Its_Most_Members()
    {
        var rule = new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.RandomActorSet, MinTargets = 1, MaxTargets = 3 };
        var slot = Slot(10, SlotTimer.Of(1), target: rule);
        var (ctx, _, casts) = Fight(Creature(slot), party: Standard);
        Run(ctx, 999.5);
        var counts = casts.GroupBy(c => c.Members.Length).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal([1, 2, 3], counts.Keys.Order());
        foreach (var n in counts.Values) Assert.InRange(n, 290, 380);
        // Each member in about a half of the casts: (1 + 2 + 3) / 3 / 4.
        foreach (var n in Members(casts).Values) Assert.InRange(n, 440, 560);
        Assert.All(casts, c => Assert.Equal(c.Members.Length, c.Members.Distinct().Count()));
    }

    [Fact]
    public void The_Closest_And_Furthest_Sets_Hit_Members_In_Melee_And_At_Range()
    {
        var closest = RuleMembers(new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.ClosestActorSet, MaxTargets = 4 });
        // Helena and Mara are melee (a parry chance), Vigour and Elarion at range.
        Assert.Equal(new Dictionary<string, int> { ["Helena"] = 1000, ["Mara"] = 1000 }, closest);
        var furthest = RuleMembers(new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.FurthestActorSet, MaxTargets = 1 });
        Assert.Equal(["Elly", "Healy"], furthest.Keys.Order());
        Assert.InRange(furthest["Healy"], 440, 560);
    }

    [Fact]
    public void The_Remaining_Health_Set_Hits_The_Members_By_Health()
    {
        var rule = new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.RemainingHealthActorSet, MaxTargets = 1 };
        var least = RuleMembers(rule, setup: ctx => ctx.Party[2].Health.Lose(100, ctx));
        Assert.Equal(new Dictionary<string, int> { ["Elly"] = 1000 }, least);
        var most = RuleMembers(rule with { HealthOrder = CreatureHealthOrder.MostHealthLeft }, setup: ctx =>
        {
            foreach (var m in ctx.Party.Where(m => m.Spec.Name != "Mara")) m.Health.Lose(100, ctx);
        });
        Assert.Equal(new Dictionary<string, int> { ["Mara"] = 1000 }, most);
    }

    [Fact]
    public void A_Role_Preferring_Set_Hits_A_Member_Of_The_Role()
    {
        var members = RuleMembers(new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.RandomPreferRoleActorSet, PreferredRole = Role.Healer });
        Assert.Equal(new Dictionary<string, int> { ["Healy"] = 1000 }, members);
        var noRole = RuleMembers(new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.RandomPreferTagActorSet });
        foreach (var n in noRole.Values) Assert.InRange(n, 200, 300);
    }

    [Fact]
    public void A_Faction_Or_Boss_Area_Rule_Hits_Every_Living_Member()
    {
        foreach (var acquisition in new[] { CreatureTargetAcquisition.AllCharactersWithOfFaction, CreatureTargetAcquisition.BossArea })
        {
            var members = RuleMembers(new CreatureTargetRule { Acquisition = acquisition }, setup: ctx => ctx.Kill(ctx.Party[3]));
            Assert.Equal(new Dictionary<string, int> { ["Helena"] = 1000, ["Healy"] = 1000, ["Elly"] = 1000 }, members);
        }
    }

    [Fact]
    public void An_Area_Hits_Each_Member_At_Its_Hit_Share()
    {
        var all = RuleMembers(new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.SphereAoe });
        Assert.All(all.Values, n => Assert.Equal(1000, n));
        var slot = Slot(10, SlotTimer.Of(1), target: null) with { Area = true, Target = null };
        var tuning = new EnemyAbilityTuning(hitShares: new Dictionary<int, double> { [10] = 0.25 });
        var (ctx, _, casts) = Fight(Creature(slot), party: Standard, tuning: tuning);
        Run(ctx, 999.5);
        foreach (var n in Members(casts).Values) Assert.InRange(n, 200, 300);
    }

    [Fact]
    public void An_Area_With_No_Rule_Hits_The_Threat_Target_At_Its_Picked_Hit_Share_And_The_Others_At_Their_Hit_Share()
    {
        var slot = Slot(10, SlotTimer.Of(1), target: null) with { Area = true, Target = null };
        var tuning = new EnemyAbilityTuning(hitShares: new Dictionary<int, double> { [10] = 0.1 },
            pickedHitShares: new Dictionary<int, double> { [10] = 0.75 });
        var (ctx, _, casts) = Fight(Creature(slot), party: Standard, tuning: tuning);
        Run(ctx, 999.5);
        // 1,000 casts: Helena, the threat target, in about 750; each other member in about 100.
        var members = Members(casts);
        Assert.InRange(members["Helena"], 700, 800);
        foreach (var name in new[] { "Healy", "Elly", "Mara" }) Assert.InRange(members[name], 70, 130);
    }

    [Fact]
    public void An_Area_With_A_Rule_Hits_Its_Picked_Members_At_Its_Picked_Hit_Share_And_The_Others_Where_A_Hit_Share_Is_Set()
    {
        var rule = new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.Threat };
        var slot = Slot(10, SlotTimer.Of(1), target: rule) with { Area = true };
        // No value set: the rule's member alone, as for a slot with no area.
        var (ctx, _, casts) = Fight(Creature(slot), party: Standard);
        Run(ctx, 999.5);
        Assert.Equal(new Dictionary<string, int> { ["Helena"] = 1000 }, Members(casts));
        // A picked hit share of 0.5 and a hit share of 0.25.
        var tuning = new EnemyAbilityTuning(hitShares: new Dictionary<int, double> { [10] = 0.25 },
            pickedHitShares: new Dictionary<int, double> { [10] = 0.5 });
        (ctx, _, casts) = Fight(Creature(slot), party: Standard, tuning: tuning);
        Run(ctx, 999.5);
        var members = Members(casts);
        Assert.InRange(members["Helena"], 450, 550);
        foreach (var name in new[] { "Healy", "Elly", "Mara" }) Assert.InRange(members[name], 200, 300);
    }

    [Fact]
    public void A_Hit_Lands_At_Its_Effects_Share()
    {
        var hits = new List<int>();
        void Count(SimulationContext _, EnemyTarget enemy) => enemy.SlotHit += (_, _, _, _, hit, _) => hits.Add(hit.EffectId);
        var slot = Slot(10, SlotTimer.Of(1), hits: [FlatHit(), FlatHit() with { EffectId = 2 }]);
        // Effect 2 never lands; effect 1 at a share of 0.5.
        var tuning = new EnemyAbilityTuning(effectShares: new Dictionary<(int, int), double> { [(10, 1)] = 0.5, [(10, 2)] = 0 });
        var (ctx, _, casts) = Fight(Creature(slot), tuning: tuning, before: Count);
        Run(ctx, 999.5);
        Assert.Equal(1000, casts.Count);
        Assert.DoesNotContain(2, hits);
        Assert.InRange(hits.Count, 450, 550);
    }

    [Fact]
    public void A_Self_Rule_Hits_No_Member()
    {
        var slot = Slot(10, SlotTimer.Of(1), target: new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.Self });
        var (ctx, _, casts) = Fight(Creature(slot), party: Standard);
        Run(ctx, 10);
        Assert.All(casts, c => Assert.Empty(c.Members));
        Assert.Equal(0, ctx.HeroMember.DamageHistory.Count);
    }

    [Fact]
    public void The_Threat_Target_Is_The_Tank_Then_A_Random_Living_Member_Held_Until_It_Dies()
    {
        var (ctx, enemy, _) = Fight(Creature(Slot(10, SlotTimer.Of(1))), party: Standard);
        Assert.Same(ctx.HeroMember, enemy.ThreatTarget);
        ctx.Kill(ctx.HeroMember);
        var held = enemy.ThreatTarget!;
        Assert.NotSame(ctx.HeroMember, held);
        for (int i = 0; i < 20; i++) Assert.Same(held, enemy.ThreatTarget);
        ctx.Kill(held);
        var next = enemy.ThreatTarget!;
        Assert.False(next.Health.IsDead);
        Assert.NotSame(held, next);
        // Over many fights each of the three others is the first held member.
        var firsts = Enumerable.Range(1, 600).Select(seed =>
        {
            var (c, e, _) = Fight(Creature(Slot(10, SlotTimer.Of(1))), party: Standard, seed: seed);
            c.Kill(c.HeroMember);
            return e.ThreatTarget!.Spec.Name;
        }).GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
        foreach (var n in firsts.Values) Assert.InRange(n, 160, 240);
    }

    [Fact]
    public void A_Channel_Hit_Of_The_Channels_Rows_Lands_Once_A_Tick_And_A_Debuff_Of_Its_Own_Rows_Ticks()
    {
        // Sanguine Ritual (2180): effect 3037's period and duration are the channel's rows, an instant hit at each tick.
        var ritual = SanguineOracleGameCreature.Abilities.First(s => s.AbilityId == 2180).Hits.Single(h => h.EffectId == 3037);
        Assert.Null(ritual.Period);
        Assert.Null(ritual.Duration);
        // Arcane Volley (749): effect 908 has its own Debuff rows, a periodic hit of 1.5 s for 6 s, 10 stacks.
        var volley = NoorTheBetrayerGameCreature.Abilities.First(s => s.AbilityId == 749).Hits.Single(h => h.EffectId == 908);
        Assert.Equal(1.5, volley.Period);
        Assert.Equal(6.0, volley.Duration);
        Assert.Equal(10, volley.MaxStacks);
    }

    [Fact]
    public void The_Threat_Target_Of_A_Dps_Hero_Is_The_Tank_Member_And_The_Hero_Under_Taunt()
    {
        PartyMemberSpec[] party = [new("Tanky", Role.Tank, "Helena", 500, 500), .. Standard[..2]];
        var (ctx, enemy, _) = Fight(Creature(Slot(10, SlotTimer.Of(1))), "Rime", party);
        Assert.Equal("Tanky", enemy.ThreatTarget!.Spec.Name);
        Assert.Equal(0.0, Targets(ctx));
        ctx.Taunt(enemy);
        Assert.Same(ctx.HeroMember, enemy.ThreatTarget);
        Assert.Equal(1.0, Targets(ctx));
        Run(ctx, SimulationContext.TauntSeconds - 0.01);
        Assert.Same(ctx.HeroMember, enemy.ThreatTarget);
        Run(ctx, SimulationContext.TauntSeconds + 0.01);
        Assert.Equal("Tanky", enemy.ThreatTarget!.Spec.Name);
    }

    private static double Targets(SimulationContext ctx) =>
        Core.APL.Expressions.PropertyExpression.Named["target.targets_hero"].Value(ctx.Player, ctx);

    [Fact]
    public void A_Hits_Raw_Amount_Is_Coefficient_Times_Attribute_Times_The_Damage_Scale()
    {
        // Barbarous Lasher (creature 128) at difficulty 47: Attack is 2.97 x 120 x 175.45.
        var lasher = GameCreatures.ById(128)!;
        var attack = lasher.Abilities.Single(s => s.AbilityId == 610).Hits[0];
        Assert.Equal(62530.38, EnemyActions.RawAmount(attack, lasher, Level47, 1.0), 2);
        Assert.Equal(2.97 * 120 * DifficultyScaling.WithDifficulty(1)!.Damage * 1.1, EnemyActions.RawAmount(attack, lasher, DifficultyScaling.WithDifficulty(1)!, 1.1), 6);
        // A preset without ApplySourceDifficultyMultipliers has no difficulty scale.
        Assert.Equal(120, EnemyActions.RawAmount(FlatHit(), lasher, Level47, 1.0), 6);
    }

    [Fact]
    public void A_Hit_Of_A_Coefficient_That_Names_No_Attribute_Multiplies_The_Effects_Scaled_Attribute()
    {
        // Blade of Cithrel (creature 166, Strength, Agility and Intellect 120) at difficulty 47: the DamageCoefficient keys of
        // Attack (effect 896, 1.82) and Slicing Blades (893, 1.95) with the effects' scalesOff Strength, Ice Breaker (895,
        // 4.31) with Intellect.
        var blade = GameCreatures.ById(166)!;
        CreatureAbilityHit HitOf(int ability) => blade.Abilities.Single(s => s.AbilityId == ability).Hits[0];
        Assert.Equal(CreatureAttribute.Strength, HitOf(740).Attribute);
        Assert.Equal(CreatureAttribute.Strength, HitOf(737).Attribute);
        Assert.Equal(CreatureAttribute.Intellect, HitOf(738).Attribute);
        Assert.Equal(1.82 * 120 * 175.45, EnemyActions.RawAmount(HitOf(740), blade, Level47, 1.0), 2);
        Assert.Equal(1.95 * 120 * 175.45, EnemyActions.RawAmount(HitOf(737), blade, Level47, 1.0), 2);
        Assert.Equal(4.31 * 120 * 175.45, EnemyActions.RawAmount(HitOf(738), blade, Level47, 1.0), 2);
        // Blazing Earth (effect 2331) is a share of the target's maximum health: a user-defined calculation, no raw amount.
        var fodir = GameCreatures.ById(FodirKaldurGameCreature.ID)!;
        var blazing = fodir.Abilities.SelectMany(s => s.Hits).First(h => h.EffectId == 2331);
        Assert.Equal(CreatureAttribute.UserDefined, blazing.Attribute);
        Assert.Equal(0.0, EnemyActions.RawAmount(blazing, fodir, Level47, 1.0));
    }

    [Fact]
    public void The_Enemys_Damage_Scales_Multiply_Its_Hits()
    {
        double raw = 0;
        var (ctx, _, _) = Fight(Creature(Slot(10, SlotTimer.Of(1))), before: (c, enemy) =>
        {
            enemy.DamageScales.Add(1.5);
            enemy.Auras.Apply(AuraDef.Internal("Weakened", 0, 1, StatModifier.More(StatType.DamageScale, 0.5)), SimTime.Zero);
            c.HeroMember.DamageTaken += (_, _, hit, _) => raw = hit.Amount;
        });
        Run(ctx, 0.5);
        Assert.Equal(120 * 1.5 * 0.5, raw, 6);
    }

    [Fact]
    public void A_Periodic_Hit_Ticks_By_Its_Period_For_Its_Duration_With_Its_Stacks()
    {
        var slot = Slot(10, SlotTimer.Of(4), hits: [FlatHit(period: 2, duration: 6, stacks: 3)]);
        var (ctx, _, _) = Fight(Creature(slot));
        var ticks = new List<(double At, double Amount)>();
        ctx.HeroMember.DamageTaken += (_, _, hit, c) => ticks.Add((c.CurrentTime.TotalSeconds, hit.Amount));
        // Applications at 0 and 4 s; the second, before the tick at 4 s, adds a stack and runs the duration to 10 s.
        Run(ctx, 4.5);
        ctx.StopEnemyActions(ctx.AllEnemies[0]);
        Run(ctx, 20);
        Assert.Equal([(2.0, 120.0), (4.0, 240.0), (6.0, 240.0), (8.0, 240.0), (10.0, 240.0)], ticks);
    }

    [Fact]
    public void A_Stun_Stops_The_Heros_Casts_For_Its_Duration()
    {
        var stun = new CreatureAbilityEffect(5, "Stunned", CreatureEffectTags.Stun, 3, null, null, []);
        var slot = Slot(10, SlotTimer.Of(60), initial: SlotTimer.Of(1)) with { Applies = [stun] };
        var (ctx, _, _) = Fight(Creature(slot));
        Run(ctx, 1);
        Assert.Equal(SimTime.FromSeconds(4), ctx.HeroStunnedUntil);
        var ability = ctx.Player.Abilities.First(a => a.CanCast(ctx));
        Assert.False(ctx.BeginCast(ctx.Player, ability, ctx.AllEnemies[0]).Succeeded);
        Run(ctx, 4);
        Assert.True(ctx.BeginCast(ctx.Player, ability, ctx.AllEnemies[0]).Succeeded);
    }

    [Fact]
    public void An_Applied_Modifier_Is_An_Aura_On_The_Member()
    {
        var crush = new CreatureAbilityEffect(730, "Crush Armor", CreatureEffectTags.Debuff, 12, null, 99, [new("Armor", "Multiplicitive", 0.9)]);
        var slot = Slot(10, SlotTimer.Of(1)) with { Applies = [crush] };
        var (ctx, _, _) = Fight(Creature(slot));
        double armor = ctx.MemberStat(ctx.HeroMember, StatType.Armor);
        Run(ctx, 1.5);
        Assert.Equal(2, ctx.Player.Auras.GetStacks(EnemyActions.AuraOf(crush)!, ctx.CurrentTime));
        Assert.Equal(armor * 0.8, ctx.MemberStat(ctx.HeroMember, StatType.Armor), 6);
    }

    [Fact]
    public void A_Cast_At_A_Member_That_Takes_No_Damage_Has_Its_Cast_Time_And_No_Hit()
    {
        var rule = new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.RandomPreferRoleActorSet, PreferredRole = Role.Healer };
        var (ctx, enemy, casts) = Fight(Creature(Slot(10, SlotTimer.Of(10), castTime: 2, target: rule)), party: Standard);
        int healerHits = 0;
        ctx.Party[1].DamageTaken += (_, _, _, _) => healerHits++;
        Run(ctx, 1);
        Assert.True(enemy.IsCasting);
        Assert.Equal("Healy", casts.Single().Members.Single().Spec.Name);
        Run(ctx, 30);
        Assert.Equal(3, casts.Count);
        Assert.Equal(0, healerHits);
        Assert.Equal(0, ctx.HeroMember.DamageHistory.Count);
    }

    [Fact]
    public void A_Channel_Hits_At_Each_Tick()
    {
        var slot = Slot(10, SlotTimer.Of(60), castTime: 1) with { ChannelTime = 3.5, ChannelTick = 0.5 };
        var (ctx, enemy, _) = Fight(Creature(slot));
        var at = new List<double>();
        ctx.HeroMember.DamageTaken += (_, _, _, c) => at.Add(c.CurrentTime.TotalSeconds);
        Run(ctx, 2);
        Assert.True(enemy.IsCasting);
        Run(ctx, 10);
        Assert.Equal([1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5], at);
        Assert.False(enemy.IsCasting);
    }

    [Fact]
    public void An_Enemy_Leaving_Combat_Casts_No_More()
    {
        var (ctx, enemy, casts) = Fight(Creature(Slot(10, SlotTimer.Of(1))));
        Run(ctx, 2.5);
        ctx.RemoveEnemy(enemy, defeated: true, died: true);
        Run(ctx, 10);
        Assert.Equal(3, casts.Count);
    }
}
