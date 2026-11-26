namespace FellowshipSim.Core.Domain;

/// <summary>
/// How a creature ability slot starts a cast: the asset property <c>ActivationType</c> of an <c>AIBC_*</c> phase ability
/// (game data <c>activation</c> of a creature's <c>abilities[]</c> entry).
/// </summary>
public enum CreatureActivation
{
    TimerBased,
    Passive,
    Manual,
    OnDeath,
    OnGameplayEvent,
    ChargeBased,
    Timeline,
}
