using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One logged hit on the player and the engine's result of it (<see cref="SimulationContext.DealDamageTo"/>): the school and
/// preset flags the replay gave it, and the chances of the hit's outcomes the engine had (<see cref="SimulationContext.IncomingChances"/>).
/// <see cref="HookParts"/> is the hit's logged <c>absorbed</c> parts of the hooks after the absorbs: Aura of Deferred Fate's
/// Stagger (1002739) and Aura of Solace's transfer (1002666). <see cref="Armor"/> is the member's
/// <see cref="StatType.Armor"/> at the hit (<see cref="SimulationContext.MemberStat"/>).
/// </summary>
/// <remarks>
/// The log's fields (data/research/tank-healer/absorb-driver/answer.md, writer 0x145296FB0): <c>absorbed</c> is the
/// absorbed damage A and the hooks' parts; <c>amount</c> is clamp(H + A − the absorb pool left, 0, health − min health),
/// with H the health lost (driver 0x1450DCF40: H = max(round(T × DamageMitigationScale) − A, 0), less the hooks' parts).
/// With a pool left above 0 (<see cref="LogHitTaken.AbsorbLeft"/>) the absorbs took the whole hit and H is 0; with none
/// left H is amount + overkill − A.
/// </remarks>
public sealed record HitTakenPair(LogHitTaken Log, DamageTaken Engine, DamageSchool School, EffectCalculationFlags Flags, IncomingHitChances Chances,
    bool ByLogRule = false, double HookParts = 0.0, double Armor = 0.0)
{
    /// <summary>The log's health lost to the hit, H.</summary>
    public double LogHealthLoss => HealthLoss(Log, HookParts);

    /// <summary>The health <paramref name="log"/> takes, H, with <paramref name="hookParts"/> its logged parts of the hooks.</summary>
    public static double HealthLoss(LogHitTaken log, double hookParts) =>
        log.AbsorbLeft > 0 ? 0.0 : Math.Max(log.HealthAmount - (log.Absorbed - hookParts), 0.0);

    /// <summary>
    /// The player's health after <paramref name="log"/>: the logged <c>hitPoints</c> (health before the hit less
    /// <c>amount</c>) with <c>amount</c> + <c>overkill</c> added back and H taken off. A hit's <c>amount</c> has the absorbed
    /// part in it when no absorb pool is left, so <c>hitPoints</c> is that part below the health.
    /// </summary>
    public static double HealthAfter(LogHitTaken log, double hp, double hookParts) =>
        log.Overkill > 0 ? hp : hp + log.HealthAmount - HealthLoss(log, hookParts);

    /// <summary>The log's damage after mitigation, T: the absorbed damage, the hooks' parts and H.</summary>
    public double LogAfterMitigation => Log.Absorbed + LogHealthLoss;

    /// <summary>The engine's damage after mitigation: its unmitigated − mitigated.</summary>
    public double EngineAfterMitigation => Engine.Unmitigated - Engine.Mitigated;
}
