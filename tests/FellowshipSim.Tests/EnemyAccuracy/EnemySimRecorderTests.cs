using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>The sim's side of the enemy accuracy measure (<see cref="EnemySimRecorder"/>) on a hand-made creature's casts.</summary>
public class EnemySimRecorderTests
{
    private static CreatureAbilityHit Hit(double coefficient, double? period = null, double? duration = null) =>
        new() { EffectId = 1, Name = "Hit", Coefficient = coefficient, Attribute = CreatureAttribute.Strength, School = DamageSchool.Physical,
            CalculationPreset = "FlatTrue", Period = period, Duration = duration };

    private static CreatureAbilitySlot Slot(int id, double cooldown, int priority, double castTime, CreatureTargetRule target, CreatureAbilityHit hit) => new()
    {
        AbilityId = id, AbilityName = $"Ability {id}", PhaseTag = EnemyActions.DefaultCombatPhase, PhaseName = "Default Combat", Priority = priority,
        Cooldown = SlotTimer.Of(cooldown), CastTime = castTime, CastInterruptible = true, Target = target, Hits = [hit],
    };

    // A Helena hero with a healer and two DPS members, who take no damage in a tank's sim, and one enemy of a creature of
    // Strength 120: an instant threat hit of 1 × 120 each 5 s, and an area cast of 2 s each 20 s whose hit ticks 3 times
    // (period 2 s, duration 6 s) at 0.5 × 120.
    private static EnemySideTally Fight(EnemyAbilityTuning? tuning, double seconds)
    {
        var strike = Slot(10, 5, 1, 0, new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.AIThreat, Selection = CreatureTargetSelection.Threat }, Hit(1));
        var nova = Slot(20, 20, 2, 2, new CreatureTargetRule { Acquisition = CreatureTargetAcquisition.SphereAoe }, Hit(0.5, period: 2, duration: 6));
        var creature = new CodexCreature(9001, "Test Creature", null, 1000, 0, 0, 120, 120, 120, 0, 0, [], [], [], () => [strike, nova]);

        var recorder = new EnemySimRecorder();
        var hero = recorder.Attach(HeroImporter.Import(new CharacterBuild { Hero = "Helena", Stamina = 500 }));
        var ctx = new SimulationContext(hero) { Deaths = false };
        ctx.SeedRolls(1);
        if (tuning != null) ctx.EnemyTuning = tuning;
        hero.BeginFight(ctx);
        ctx.MakeParty([new("Healy", Role.Healer, "Vigour", 450, 300), new("Elly", Role.Dps, "Elarion", 450, 300), new("Mara", Role.Dps, "Mara", 450, 300)]);
        var enemy = ctx.AddEnemy(1, 1, "Test");
        ctx.Player.CurrentTarget = enemy;
        ctx.StartEnemyActions(enemy, creature, DifficultyScaling.WithDifficulty(47)!);
        ctx.RunUntil(SimTime.FromSeconds(seconds));
        return recorder.Finish();
    }

    [Fact]
    public void Each_Cast_Hits_Every_Member_Its_Rule_Picked_With_Its_Raw_Amount()
    {
        var creature = Fight(null, 30).Creatures[9001];
        Assert.Equal(30, creature.Seconds, 9);

        // The area cast begins at 0 and 22 s (its 20 s cooldown from its end at 2 s), and ends at 2 and 24 s.
        var nova = creature.Abilities[20];
        Assert.Equal(2, nova.Casts);
        Assert.Equal([2.0], nova.FirstCasts);
        Assert.Equal([22.0], nova.Intervals);
        Assert.Equal(2, nova.Begun);
        Assert.Equal(0, nova.Stopped);
        Assert.Equal(4.0, EnemyAccuracyReport.MembersACast(nova));
        // Each of the 4 members, 3 ticks a cast.
        Assert.Equal(24, nova.Hits);
        Assert.Equal([6L, 6L, 12L], nova.RoleHits);
        Assert.Equal(Enumerable.Repeat(60.0, 8), nova.PeriodicHits);
        Assert.Empty(nova.DirectHits);
        Assert.Equal(24 * 60, nova.Unmitigated, 9);

        // The threat hit at 2 s (after the area cast), then each 5 s: 2, 7, 12, 17, 24, 29 s, on the tank alone.
        var strike = creature.Abilities[10];
        Assert.Equal(6, strike.Casts);
        Assert.Equal([2.0], strike.FirstCasts);
        Assert.Equal([5.0, 5.0, 5.0, 7.0, 5.0], strike.Intervals);
        Assert.Equal(0, strike.Begun);
        Assert.Equal([6L, 0L, 0L], strike.RoleHits);
        Assert.Equal(Enumerable.Repeat(120.0, 6), strike.DirectHits);
        Assert.Equal(1.0, EnemyAccuracyReport.MembersACast(strike));
        Assert.Equal(EnemyDamageClass.Physical, strike.Class);
    }

    [Fact]
    public void A_Thinned_List_Keeps_Its_Sorted_Values_At_Every_Nth_Place()
    {
        var tally = new EnemyAbilityTally();
        tally.DirectHits.AddRange([10, 9, 8, 7, 6, 5, 4, 3, 2, 1]);
        tally.Thin(3);
        Assert.Equal([2.0, 5.0, 8.0], tally.DirectHits);
    }

    [Fact]
    public void A_Cast_The_Party_Stops_Is_Stopped_By_The_DPS_Heroes_At_Its_Stop_Seconds()
    {
        var tuning = new EnemyAbilityTuning(stops: new Dictionary<int, (double, double)> { [20] = (1.0, 0.5) });
        var nova = Fight(tuning, 30).Creatures[9001].Abilities[20];
        Assert.Equal(0, nova.Casts);
        Assert.True(nova.Begun >= 2);
        Assert.Equal(nova.Begun, nova.Stopped);
        Assert.Equal(nova.Stopped, nova.DpsStopped);
        Assert.All(nova.DpsStopSeconds, s => Assert.Equal(0.5, s, 9));
        Assert.Equal(0, nova.Hits);
    }
}
