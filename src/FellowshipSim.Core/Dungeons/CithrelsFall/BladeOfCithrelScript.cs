namespace FellowshipSim.Core.Dungeons.CithrelsFall;

/// <summary>
/// Blade of Cithrel (creature 166, the game's <c>FK_ElfDuelist</c>): its passive Enrage (ability 739, slot unlocked at
/// difficulty <see cref="EnrageDifficultyUnlocked"/>) gives it Enraged (effect 894) as its health share falls under
/// <see cref="EnrageHealthShare"/>, for the rest of its life: <see cref="EnrageHaste"/> haste on its casts and auto attacks.
/// </summary>
public sealed class BladeOfCithrelScript : CreatureScript
{
    /// <summary>Game data: Enrage, ability 739, the Passive slot of Blade of Cithrel.</summary>
    public const int EnrageId = 739;

    /// <summary>Game data: <c>DifficultyUnlocked</c> of Blade of Cithrel's Enrage slot.</summary>
    public const int EnrageDifficultyUnlocked = 19;

    /// <summary>
    /// Game data: tuning <c>HealthPercentageThreshold</c> of ability 739. Logs: Enraged (1000894) lands on the Blade at 27% to
    /// 30% health (1p7AXmHfwV9CYMxR fight 30, 4 instances; Fc8v6yWxD14GQMnV fight 19, 4 instances), and never on a player.
    /// </summary>
    public const double EnrageHealthShare = 0.3;

    /// <summary>
    /// Game data: tuning <c>HasteBonus</c> (Haste, Additive) of ability 739, effect 894. Logs: Slicing Blades' 1.5 s cast takes
    /// 1.13 s and Ice Breaker's 1.14 s after Enraged (1p7AXmHfwV9CYMxR fight 30, Fc8v6yWxD14GQMnV fight 19); the auto attack
    /// of 2.5 s casts each 1.871 s (464 intervals in the Cithrel's Fall fights).
    /// </summary>
    public const double EnrageHaste = 0.35;

    public override int CreatureId => Domain.BladeOfCithrelGameCreature.ID;

    public override void Begin(EnemyRun run)
    {
        if (run.Enemy.Difficulty is not { } difficulty || difficulty.Difficulty < EnrageDifficultyUnlocked) return;
        run.AtHealthShare(EnrageHealthShare, r => r.Haste += EnrageHaste);
    }
}
