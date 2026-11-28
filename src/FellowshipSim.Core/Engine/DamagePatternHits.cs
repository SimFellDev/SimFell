using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// The start of a fight's <see cref="DamagePattern"/> (<see cref="DamagePatternRun"/>). A training fight is a boss phase from
/// its start, with the fight's first training dummy as each hit's enemy, so an aura of the hero's on it with the outgoing
/// damage attribute scales the hits and a proc of the hero's on its attacker hits it.
/// </summary>
public static class DamagePatternHits
{
    /// <summary>The pattern of a training fight at <paramref name="difficulty"/>, its enemy <paramref name="enemy"/>; started.</summary>
    public static DamagePatternRun BeginTraining(SimulationContext ctx, DamagePattern pattern, EnemyTarget enemy, DifficultyLevel difficulty)
    {
        var run = new DamagePatternRun(ctx, pattern, difficulty, phase => phase != IncomingHitPhase.Trash, _ => enemy);
        run.Update();
        return run;
    }
}
