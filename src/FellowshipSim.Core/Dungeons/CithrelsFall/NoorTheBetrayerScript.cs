namespace FellowshipSim.Core.Dungeons.CithrelsFall;

/// <summary>
/// Noor, The Betrayer (creature 168, the game's <c>FK_BossRangerCaptain</c>): Cold-blooded Twist (ability 747,
/// <c>GA_FK_BossRangerCaptain_LeapAndBigCrosses</c>) casts its crosses in a loop, the first its slot's cast, and stays active
/// through the others until its end (<see cref="EndDelaySeconds"/>). The number of crosses goes up as Noor's health falls
/// (<see cref="Crosses"/>).
/// </summary>
public sealed class NoorTheBetrayerScript : CreatureScript
{
    /// <summary>Game data: Cold-blooded Twist, ability 747.</summary>
    public const int ColdBloodedTwistId = 747;

    /// <summary>
    /// Game data: the cast of each cross after the first, row <c>FK_BossRangerCaptain.BigCross.CastingDuration</c>
    /// (<c>SetDynamicDuration</c> at ubergraph 388).
    /// </summary>
    public const double OtherCrossCastSeconds = 0.5;

    /// <summary>Game data: the <c>Delay</c> after each cross's cast, ubergraph 1733.</summary>
    public const double CrossDelaySeconds = 0.2;

    /// <summary>Game data: <c>EndAbilityDelay</c>, <c>WaitDelayCR</c> at ubergraph 783 after the last cross, then <c>K2_EndAbility</c> at 1443.</summary>
    public const double TwistEndAbilityDelaySeconds = 0.5;

    /// <summary>
    /// Game data: <c>GetLeapChargeCount</c>, the crosses of a Twist: <c>InitialCharge</c> 3 at a health share of 0.75 or more,
    /// 4 at 0.5 or more, 5 at 0.25 or more, 6 under it. UNVERIFIED: the sim takes the health share at the first cross's end,
    /// the game at each pass of the loop.
    /// </summary>
    public static int Crosses(double healthShare) => healthShare >= 0.75 ? 3 : healthShare >= 0.5 ? 4 : healthShare >= 0.25 ? 5 : 6;

    private EnemyRun? _run;

    public override int CreatureId => Domain.NoorTheBetrayerGameCreature.ID;

    public override void Begin(EnemyRun run) => _run = run;

    /// <summary>
    /// Cold-blooded Twist after its first cross: each cross's delay, the other crosses' casts, then the end delay. 3 to 6 crosses
    /// end it 2.1 to 4.2 s after the first cross's cast. Logs: each cross has a cast event, and the next auto attack is 2.84 s
    /// (median) after one, 201 casts over the 10 Cithrel's Fall files. The sim hits once a Twist, at the first cross.
    /// </summary>
    public override double EndDelaySeconds(CreatureAbilitySlot slot) => slot.AbilityId == ColdBloodedTwistId
        ? CrossDelaySeconds + (Crosses(_run?.HealthShare ?? 1) - 1) * (OtherCrossCastSeconds + CrossDelaySeconds) + TwistEndAbilityDelaySeconds
        : 0;
}
