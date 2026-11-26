namespace FellowshipSim.Core.Dungeons.EmpyreanSands;

/// <summary>
/// Tombguard Reaver (creature 175, the game's <c>DD_DesertWarrior</c>): the delays of its abilities' graphs after their hits,
/// which its slots lack. Both abilities commit at their cast's end, as the slots do with no script.
/// </summary>
public sealed class TombguardReaverScript : CreatureScript
{
    /// <summary>Game data: Whirlwind, ability 781 (<c>GA_DD_DesertWarrior_ChanneledAOE</c>).</summary>
    public const int WhirlwindId = 781;

    /// <summary>Game data: Charge, ability 780 (<c>GA_DD_DesertWarrior_Charge</c>).</summary>
    public const int ChargeId = 780;

    /// <summary>
    /// <c>GA_DD_DesertWarrior_ChanneledAOE.StayInAbilityDelay</c>: <c>WaitDelayCR</c> at ubergraph 3920 after the channel's
    /// <c>OnFinished</c>, then <c>K2_EndAbility</c> at 3905. The 0.01 s <c>Delay</c> between the cast and the channel (2393) is
    /// not modeled. UNVERIFIED.
    /// </summary>
    public const double WhirlwindEndDelaySeconds = 1.0;

    /// <summary>
    /// <c>GA_DD_DesertWarrior_Charge</c> property <c>Stay In Ability Delay</c>: <c>WaitDelayCR</c> at ubergraph 1265 once the
    /// charge reaches its point, then <c>K2_EndAbility</c> at 1469. UNVERIFIED.
    /// </summary>
    public const double ChargeStayDelaySeconds = 0.5;

    /// <summary>Row <c>DD_DesertWarrior.Charge.Distance</c>: the charge's length to its point on the navmesh, in units.</summary>
    public const double ChargeDistance = 2000;

    /// <summary>Row <c>DD_DesertWarrior.Charge.Speed</c>: <c>MoveToLocationUsingPathFixedSpeed</c> at ubergraph 771, units a second.</summary>
    public const double ChargeSpeed = 3100;

    public override int CreatureId => TombguardReaverGameCreature.ID;

    public override void Begin(EnemyRun run)
    {
    }

    public override double EndDelaySeconds(CreatureAbilitySlot slot) => slot.AbilityId switch
    {
        WhirlwindId => WhirlwindEndDelaySeconds,
        // The charge's travel at its speed, then its stay delay. The hits are at the cast's end.
        ChargeId => ChargeDistance / ChargeSpeed + ChargeStayDelaySeconds,
        _ => 0,
    };
}
