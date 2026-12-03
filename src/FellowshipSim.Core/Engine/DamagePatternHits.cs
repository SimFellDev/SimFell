using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

public static class DamagePatternHits
{
    public static DamagePatternRun BeginTraining(SimulationContext ctx, DamagePattern pattern, EnemyTarget enemy, DifficultyLevel difficulty)
    {
        var run = new DamagePatternRun(ctx, pattern, difficulty, phase => phase != IncomingHitPhase.Trash, _ => enemy);
        run.Update();
        return run;
    }
}
