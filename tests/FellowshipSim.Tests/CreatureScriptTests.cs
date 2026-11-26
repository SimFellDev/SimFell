using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.CithrelsFall;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>
/// A creature script of a hand-made creature (<see cref="CreatureScript"/>, <see cref="EnemyRun"/>): phase changes on a timer
/// and at a health share, a preserved cooldown, a queued ability, paused timers, an enabled slot, the members of an ability
/// with no target rule, and the cast events.
/// </summary>
public class CreatureScriptTests
{
    private const string Default = EnemyActions.DefaultCombatPhase;
    private const string Second = "AIPhase.Test.Second";

    private static readonly DifficultyLevel Level47 = DifficultyScaling.WithDifficulty(47)!;

    private static readonly CreatureTargetRule ThreatRule = new() { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.Threat };

    private static CreatureAbilitySlot Slot(int id, double cooldown, double initial = 0, double castTime = 0, string phase = Default) => new()
    {
        AbilityId = id, AbilityName = $"Ability {id}", PhaseTag = phase, PhaseName = phase, Priority = 1,
        Cooldown = SlotTimer.Of(cooldown), InitialCooldown = initial > 0 ? SlotTimer.Of(initial) : default, CastTime = castTime, Target = ThreatRule,
    };

    private static CodexCreature Creature(params CreatureAbilitySlot[] slots) =>
        new(TestCreatureScript.TestCreatureId, "Test Creature", null, 1000, 0, 0, 120, 120, 120, 0, 0, [], [], [], () => slots);

    private static readonly PartyMemberSpec[] Standard =
    [
        new("Healy", Role.Healer, "Vigour", 450, 300), new("Elly", Role.Dps, "Elarion", 450, 300), new("Mara", Role.Dps, "Mara", 450, 300),
    ];

    /// <summary>A fight of Helena and <see cref="Standard"/> against one enemy of <paramref name="creature"/> with <paramref name="script"/>.</summary>
    private static (SimulationContext Ctx, EnemyTarget Enemy, List<(double At, int Ability, PartyMember[] Members)> Casts) Fight(
        CodexCreature creature, CreatureScript? script, Action<SimulationContext, EnemyTarget>? before = null)
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Helena", Stamina = 500 })) { Deaths = false };
        ctx.SeedRolls(1);
        ctx.MakeParty(Standard);
        var enemy = ctx.AddEnemy(1, 1, "Test");
        var casts = new List<(double, int, PartyMember[])>();
        enemy.SlotCast += (c, _, slot, members) => casts.Add((c.CurrentTime.TotalSeconds, slot.AbilityId, [.. members]));
        ctx.Player.CurrentTarget = enemy;
        before?.Invoke(ctx, enemy);
        ctx.StartEnemyActions(enemy, creature, Level47, script);
        return (ctx, enemy, casts);
    }

    private static void Run(SimulationContext ctx, double seconds) => ctx.RunUntil(SimTime.FromSeconds(seconds));

    private static IEnumerable<(double, int)> Times(List<(double At, int Ability, PartyMember[] Members)> casts) => casts.Select(c => (c.At, c.Ability));

    [Fact]
    public void A_Phase_Change_On_A_Timer_Casts_The_Slots_Of_The_New_Phase_From_Their_Initial_Cooldowns()
    {
        var creature = Creature(Slot(10, 4), Slot(20, 3, initial: 1, phase: Second));
        var script = new TestCreatureScript(run => run.After(10, r => r.ChangePhase(Second)));
        var (ctx, _, casts) = Fight(creature, script);
        Run(ctx, 18);
        // Ability 10 at 0, 4, 8 in the default phase; ability 20 from 10 s: 1 s initial cooldown, then each 3 s.
        Assert.Equal([(0.0, 10), (4.0, 10), (8.0, 10), (11.0, 20), (14.0, 20), (17.0, 20)], Times(casts));
        Assert.Equal(Second, script.Run!.Phase);
    }

    [Fact]
    public void A_Phase_Change_At_A_Health_Share_Comes_As_The_Health_Falls_To_It()
    {
        var creature = Creature(Slot(10, 100), Slot(20, 100, initial: 2, phase: Second));
        var shares = new List<(double At, double Share)>();
        var script = new TestCreatureScript(run => run.AtHealthShare(0.5, r =>
        {
            shares.Add((r.Now.TotalSeconds, r.HealthShare));
            r.ChangePhase(Second);
        }));
        // The health falls from full at 0 s to none at 100 s: half at 50 s.
        var (ctx, _, casts) = Fight(creature, script, (c, e) => e.FollowTime(c, SimTime.Zero, SimTime.FromSeconds(100)));
        Run(ctx, 60);
        Assert.Equal([(50.0, 0.5)], shares);
        Assert.Equal([(0.0, 10), (52.0, 20)], Times(casts));
    }

    [Fact]
    public void A_Phase_Change_At_A_Health_Share_Reads_The_Health_Of_An_Enemy_That_Follows_Damage()
    {
        var creature = Creature(Slot(10, 100), Slot(20, 100, phase: Second));
        var script = new TestCreatureScript(run => run.AtHealthShare(0.5, r => r.ChangePhase(Second)));
        var (ctx, enemy, casts) = Fight(creature, script);
        ctx.Schedule(SimTime.FromSeconds(7.1), _ => enemy.CurrentHealth = enemy.MaxHealth * 0.4, "Hit");
        Run(ctx, 10);
        // The health is read each 0.25 s: the share is under half at 7.25 s.
        Assert.Equal([(0.0, 10), (7.25, 20)], Times(casts));
    }

    [Fact]
    public void A_Slot_That_Preserves_Its_Cooldown_Keeps_The_Timer_Of_The_Phase_Before()
    {
        var kept = Slot(10, 20, initial: 1, phase: Second) with { PreserveCooldownBetweenPhases = true };
        var (ctx, _, casts) = Fight(Creature(Slot(10, 20), kept), new TestCreatureScript(run => run.After(5, r => r.ChangePhase(Second))));
        Run(ctx, 30);
        // Cast at 0 s in the default phase: the second phase's slot is ready at 20 s, not at 5 + 1 s.
        Assert.Equal([(0.0, 10), (20.0, 10)], Times(casts));

        var (fresh, _, freshCasts) = Fight(Creature(Slot(10, 20), kept with { PreserveCooldownBetweenPhases = false }),
            new TestCreatureScript(run => run.After(5, r => r.ChangePhase(Second))));
        Run(fresh, 30);
        Assert.Equal([(0.0, 10), (6.0, 10), (26.0, 10)], Times(freshCasts));
    }

    [Fact]
    public void A_Queued_Ability_Casts_As_The_Cast_In_Progress_Ends()
    {
        var manual = Slot(20, 0, castTime: 1) with { Activation = CreatureActivation.Manual, Cooldown = SlotTimer.Disabled };
        bool? unknown = null;
        var script = new TestCreatureScript(run => run.After(8, r =>
        {
            unknown = r.QueueAbility(99);
            Assert.True(r.QueueAbility(20));
        }));
        var (ctx, _, casts) = Fight(Creature(Slot(10, 5, castTime: 2), manual), script);
        Run(ctx, 20);
        // Ability 10 casts at 0 and 7 s (2 s cast, 5 s cooldown); the Manual slot queued at 8 s casts at that cast's end, 9 s,
        // and ability 10 is ready again at 9 + 5 s.
        Assert.Equal([(0.0, 10), (7.0, 10), (9.0, 20), (14.0, 10)], Times(casts));
        Assert.False(unknown);
    }

    [Fact]
    public void Paused_Timers_Run_On_From_Where_They_Were_Held()
    {
        var script = new TestCreatureScript(run =>
        {
            run.After(12, r => r.PauseTimers());
            run.After(20, r => r.ResumeTimers());
        });
        var (ctx, _, casts) = Fight(Creature(Slot(10, 5)), script);
        Run(ctx, 30);
        // Casts at 0, 5, 10; at 12 s the timer has 3 s left, which run from 20 s.
        Assert.Equal([0.0, 5.0, 10.0, 23.0, 28.0], casts.Select(c => c.At));
    }

    [Fact]
    public void A_Cooldown_That_Starts_In_A_Pause_Runs_From_The_Pause_End()
    {
        var script = new TestCreatureScript(run =>
        {
            run.After(8, r => r.PauseTimers());
            run.After(12, r => r.ResumeTimers());
        });
        var (ctx, _, casts) = Fight(Creature(Slot(10, 5, castTime: 2)), script);
        Run(ctx, 20);
        // Casts at 0 and 7 s; the second ends at 9 s in the pause, and its 5 s cooldown runs from 12 s.
        Assert.Equal([0.0, 7.0, 17.0], casts.Select(c => c.At));
        Assert.False(script.Run!.TimersPaused);
    }

    [Fact]
    public void A_Slot_Not_Enabled_By_Default_Casts_Once_Enabled_After_Its_Initial_Cooldown()
    {
        var off = Slot(20, 0, initial: 2) with { EnabledByDefault = false, Cooldown = SlotTimer.Disabled };
        var script = new TestCreatureScript(run =>
        {
            run.After(10, r => r.EnableAbility(20));
            run.After(30, r => r.EnableAbility(20));
        });
        var (ctx, _, casts) = Fight(Creature(off), script);
        Run(ctx, 40);
        // No cast until enabled; then one cast 2 s after each enable, as the slot has no cooldown.
        Assert.Equal([12.0, 32.0], casts.Select(c => c.At));
    }

    [Fact]
    public void A_Script_Names_The_Members_Of_An_Ability_With_No_Target_Rule()
    {
        var noRule = Slot(10, 10) with { Target = null, Hits = [new() { EffectId = 1, Name = "Hit", Coefficient = 1, Attribute = CreatureAttribute.Strength, CalculationPreset = "FlatTrue" }] };
        var script = new TestCreatureScript(_ => { }, (run, slot, members) =>
        {
            foreach (var member in run.Party) if (member.Spec.Role == Role.Healer) members.Add(member);
            return true;
        });
        var (ctx, _, casts) = Fight(Creature(noRule), script);
        Run(ctx, 25);
        Assert.Equal(3, casts.Count);
        Assert.All(casts, c => Assert.Equal(["Healy"], c.Members.Select(m => m.Spec.Name)));

        // With no script, the ability (no Area) hits no member.
        var (bare, _, bareCasts) = Fight(Creature(noRule), null);
        Run(bare, 25);
        Assert.All(bareCasts, c => Assert.Empty(c.Members));
    }

    [Fact]
    public void A_Script_Has_Each_Casts_Start_And_End()
    {
        var events = new List<(double At, string What)>();
        var slot = Slot(10, 10, castTime: 2) with { CastInterruptible = true, InterruptCooldown = SlotTimer.Of(3) };
        var script = new TestCreatureScript(run =>
        {
            run.CastStarted += (r, s) => events.Add((r.Now.TotalSeconds, $"start {s.AbilityId}"));
            run.CastEnded += (r, s, completed) => events.Add((r.Now.TotalSeconds, $"end {s.AbilityId} {completed}"));
        });
        var (ctx, enemy, _) = Fight(Creature(slot), script);
        Run(ctx, 1);
        Assert.True(ctx.Interrupt(enemy));
        Run(ctx, 7);
        // Interrupted at 1 s; cast again 3 s later, at 4 s, to its end at 6 s.
        Assert.Equal([(0.0, "start 10"), (1.0, "end 10 False"), (4.0, "start 10"), (6.0, "end 10 True")], events);
    }

    [Fact]
    public void An_Ability_That_Commits_At_Its_Cast_Start_Starts_Its_Cooldown_There()
    {
        var script = new TestCreatureScript(_ => { }) { CommitAtStart = [10] };
        var (ctx, _, casts) = Fight(Creature(Slot(10, 10, castTime: 2)), script);
        Run(ctx, 30);
        // Each 10 s, the 2 s cast inside the cooldown; with the commit at the cast's end, each 12 s.
        Assert.Equal([0.0, 10.0, 20.0, 30.0], casts.Select(c => c.At));
    }

    [Fact]
    public void An_End_Delay_Holds_The_Enemy_After_The_Abilitys_Hits()
    {
        var events = new List<(double At, string What)>();
        var script = new TestCreatureScript(run => run.CastEnded += (r, s, _) => events.Add((r.Now.TotalSeconds, $"end {s.AbilityId}")))
        {
            EndDelays = new Dictionary<int, double> { [10] = 2 },
        };
        var small = Slot(20, 100, initial: 1.5);
        var (ctx, _, casts) = Fight(Creature(Slot(10, 100, castTime: 1) with { Priority = 2 }, small), script);
        Run(ctx, 10);
        // Ability 10's cast ends at 1 s and the ability at 3 s; ability 20, ready at 1.5 s, casts at 3 s.
        Assert.Equal([(0.0, 10), (3.0, 20)], Times(casts));
        Assert.Equal((3.0, "end 10"), events[0]);
    }

    [Fact]
    public void Haste_Shortens_Casts_And_Leaves_The_Cooldowns()
    {
        var events = new List<double>();
        var script = new TestCreatureScript(run =>
        {
            run.Haste = 0.25;
            run.CastEnded += (r, _, _) => events.Add(r.Now.TotalSeconds);
        });
        var (ctx, _, casts) = Fight(Creature(Slot(10, 10, castTime: 2.5)), script);
        Run(ctx, 25);
        // A 2.5 s cast at 25% haste takes 2 s; the 10 s cooldown from its end.
        Assert.Equal([0.0, 12.0, 24.0], casts.Select(c => c.At));
        Assert.Equal([2.0, 14.0], events);
    }

    [Fact]
    public void A_Blocked_Slot_Casts_As_Its_Block_Ends_With_Its_Timer_Run_On()
    {
        var script = new TestCreatureScript(run =>
        {
            run.After(1, r => r.BlockAbility(10));
            run.After(13, r => r.UnblockAbility(10));
        });
        var (ctx, _, casts) = Fight(Creature(Slot(10, 5)), script);
        Run(ctx, 20);
        // Cast at 0 s; ready at 5 s, blocked from 1 to 13 s, so the next cast is at 13 s, then 18 s.
        Assert.Equal([0.0, 13.0, 18.0], casts.Select(c => c.At));
    }

    [Fact]
    public void A_Queued_Cast_In_Another_Phase_Raises_The_Cast_Done_And_Hit_Events()
    {
        var hit = new CreatureAbilityHit { EffectId = 1, Name = "Hit", Coefficient = 1, Attribute = CreatureAttribute.Strength, CalculationPreset = "FlatTrue" };
        var manual = Slot(20, 0, castTime: 1, phase: Second) with { Activation = CreatureActivation.Manual, Cooldown = SlotTimer.Disabled, Hits = [hit] };
        var script = new TestCreatureScript(run => run.After(5, r =>
        {
            r.ChangePhase(Second);
            r.QueueAbility(20);
        }));
        var done = new List<(double At, int Ability)>();
        var hits = new List<(double At, int Ability, double Raw)>();
        var (ctx, _, casts) = Fight(Creature(manual), script, (_, e) =>
        {
            e.SlotCastDone += (c, _, s) => done.Add((c.CurrentTime.TotalSeconds, s.AbilityId));
            e.SlotHit += (c, _, s, _, _, raw) => hits.Add((c.CurrentTime.TotalSeconds, s.AbilityId, raw));
        });
        Run(ctx, 10);
        Assert.Equal([(5.0, 20)], Times(casts));
        Assert.Equal([(6.0, 20)], done);
        // A FlatTrue hit of coefficient 1 × Strength 120 on the threat target.
        Assert.Equal([(6.0, 20, 120.0)], hits);
    }

    [Fact]
    public void A_Script_Casts_A_Slot_At_Once_As_The_Enemy_Leaves_Combat_With_Its_Cast_Ended_Stopped()
    {
        var hit = new CreatureAbilityHit { EffectId = 1, Name = "Hit", Coefficient = 1, Attribute = CreatureAttribute.Strength, CalculationPreset = "FlatTrue" };
        var slot = Slot(10, 0, castTime: 30) with { Target = null, Cooldown = SlotTimer.Disabled, Hits = [hit] };
        var events = new List<(double At, string What)>();
        var script = new TestCreatureScript(run =>
        {
            run.CastEnded += (r, s, completed) => events.Add((r.Now.TotalSeconds, $"end {s.AbilityId} {completed}"));
            run.LeftCombat += r =>
            {
                events.Add((r.Now.TotalSeconds, "left"));
                Assert.True(r.CastNow(10));
            };
        }, (run, _, members) =>
        {
            foreach (var member in run.Party) members.Add(member);
            return true;
        });
        var done = new List<double>();
        var hits = new List<(double At, double Raw)>();
        var (ctx, enemy, casts) = Fight(Creature(slot), script, (_, e) =>
        {
            e.SlotCastDone += (c, _, _) => done.Add(c.CurrentTime.TotalSeconds);
            e.SlotHit += (c, _, _, _, _, raw) => hits.Add((c.CurrentTime.TotalSeconds, raw));
        });
        Run(ctx, 7);
        enemy.Demise(ctx);
        Run(ctx, 40);
        // The 30 s cast begun at 0 s ends stopped at the death at 7 s; the slot then casts at once on the 4 members.
        Assert.Equal([(7.0, "end 10 False"), (7.0, "left")], events);
        Assert.Equal([(0.0, 10), (7.0, 10)], Times(casts));
        Assert.Equal(4, casts[1].Members.Length);
        Assert.Equal([7.0], done);
        Assert.Equal(Enumerable.Repeat((7.0, 120.0), 4), hits);
    }

    [Fact]
    public void Catalog_Finds_A_Creature_Script_By_Its_Creature_Id()
    {
        Assert.IsType<CithrelScript>(CreatureScript.For(170));
        Assert.Null(CreatureScript.For(TestCreatureScript.TestCreatureId));
        // A new instance for each enemy.
        Assert.NotSame(CreatureScript.For(170), CreatureScript.For(170));
        Assert.All(Catalog.CreatureScriptIds, id => Assert.NotNull(GameCreatures.ById(id)));
    }
}
