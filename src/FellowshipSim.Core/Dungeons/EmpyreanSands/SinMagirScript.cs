namespace FellowshipSim.Core.Dungeons.EmpyreanSands;

/// <summary>
/// Sin-Magir (creature 87, the game's <c>UB_BossArchbishop</c>), the final boss of Empyrean Sands: the rules of its abilities'
/// graphs that its slots lack. Its AI controller <c>AIBC_UB_BossArchbishop</c> has the one combat phase
/// <c>AIPhase.DefaultCombat</c>, no health threshold and no phase call. <c>NOTES.md</c> beside this file has the logs' timeline.
/// <list type="bullet">
/// <item>Penumbra casts three times back to back, then queues Ruinous Starfall (its <c>Manual</c> slot), which casts as
/// Penumbra ends <see cref="PenumbraEndDelaySeconds"/> after the third cast. The sim casts Penumbra's slot once, its first cast,
/// and holds the boss for the second and third casts and the delay (<see cref="PenumbraHoldSeconds"/>).</item>
/// <item>Penumbra and Ruinous Starfall commit as they activate, so their cooldowns run from the cast's start; Lunar Soulsear
/// commits at its cast's end.</item>
/// <item>Lunar Soulsear holds the boss <see cref="LunarSoulsearEndDelaySeconds"/> after its channel, and Ruinous Starfall
/// <see cref="RuinousStarfallEndDelaySeconds"/> after its cast.</item>
/// </list>
/// </summary>
public sealed class SinMagirScript : CreatureScript
{
    /// <summary>Game data: Lunar Soulsear, ability 458 (<c>GA_UB_BossArchbishop_FollowingCylinderAOE</c>).</summary>
    public const int LunarSoulsearId = 458;

    /// <summary>Game data: Penumbra, ability 460 (<c>GA_UB_BossArchbishop_AlternatingAOE</c>).</summary>
    public const int PenumbraId = 460;

    /// <summary>Game data: Ruinous Starfall, ability 456 (<c>GA_UB_BossArchbishop_SpawnOrbs</c>).</summary>
    public const int RuinousStarfallId = 456;

    /// <summary>
    /// <c>GA_UB_BossArchbishop_AlternatingAOE</c>: three <c>ServerStartCasting(Casting Data)</c> nodes (ubergraph 1015, 3708,
    /// 6363), each joined to the next by <c>WaitDelayCR</c> of row <c>UB_BossArchbishop.AlternatingAOE.TimeDelayBetweenEachCast</c>
    /// 0. Logs: Penumbra begincasts at 323.733, 326.237 and 328.742 s, and at 383.880, 386.385 and 388.890 s (dBgbn8wD1RxL7Kma
    /// fight 9); three a cycle in each of the 7 files (xkGbdm8aNDwTcgjF fight 2: 6 casts and 2 Starfalls).
    /// </summary>
    public const int PenumbraCasts = 3;

    /// <summary>Row <c>UB_BossArchbishop.AlternatingAOE.CastDuration</c>: each Penumbra cast's seconds, the slot's cast time.</summary>
    public const double PenumbraCastSeconds = 2.5;

    /// <summary>
    /// <c>GA_UB_BossArchbishop_AlternatingAOE</c> property <c>Stay in Ability Delay</c>: after the third cast's hit and its
    /// <c>ManuallyQueueAbility(GA_UB_BossArchbishop_SpawnOrbs_C)</c> (ubergraph 7017), <c>WaitDelayCR</c> at 7114, then
    /// <c>K2_EndAbility</c> at 132. Logs: Ruinous Starfall begins 0.5 s after the third Penumbra's end (331.242 to 331.748 s in
    /// dBgbn8wD1RxL7Kma fight 9; 391.394 to 391.894 s in the same fight's second cycle).
    /// </summary>
    public const double PenumbraEndDelaySeconds = 0.5;

    /// <summary>The hold after Penumbra's first cast: its second and third casts, then <see cref="PenumbraEndDelaySeconds"/>.</summary>
    public const double PenumbraHoldSeconds = (PenumbraCasts - 1) * PenumbraCastSeconds + PenumbraEndDelaySeconds;

    /// <summary>
    /// <c>GA_UB_BossArchbishop_FollowingCylinderAOE.StayInAbilityDelay</c>: <c>WaitDelayCR</c> at ubergraph 5213 after the
    /// channel's <c>OnFinished</c>, then <c>K2_EndAbility</c> at 1264. UNVERIFIED: no logged cast follows a channel's end
    /// within 1 s.
    /// </summary>
    public const double LunarSoulsearEndDelaySeconds = 1.0;

    /// <summary>
    /// <c>GA_UB_BossArchbishop_SpawnOrbs</c> property <c>Stay in Ability Delay</c>: <c>WaitDelayCR</c> at ubergraph 1431, then
    /// <c>K2_EndAbility</c> at 1715. UNVERIFIED: the logs' next Attack after Starfall's cast end is 0.5 s later at 393.899 to
    /// 394.399 s, but 1.8 s later at 333.753 to 335.524 s (dBgbn8wD1RxL7Kma fight 9).
    /// </summary>
    public const double RuinousStarfallEndDelaySeconds = 0.5;

    public override int CreatureId => SinMagirGameCreature.ID;

    public override void Begin(EnemyRun run)
    {
        run.CastEnded += (r, slot, completed) =>
        {
            if (slot.AbilityId == PenumbraId && completed) r.QueueAbility(RuinousStarfallId);
        };
    }

    /// <summary>
    /// <c>K2_CommitAbility</c> before <c>ServerStartCasting</c>: Penumbra (ubergraph 9290 before 1015) and Ruinous Starfall
    /// (2373 before 2411). Lunar Soulsear commits through <c>Targeted Casting Data.CommitOnFinish</c> at its cast's end. Logs:
    /// Penumbra's first begincasts 60.1 s apart (323.733 and 383.880 s in dBgbn8wD1RxL7Kma fight 9); Lunar Soulsear's casts 30.0
    /// s apart, its 2 s cast and 28 s cooldown.
    /// </summary>
    public override bool CommitsAtCastStart(CreatureAbilitySlot slot) => slot.AbilityId is PenumbraId or RuinousStarfallId;

    public override double EndDelaySeconds(CreatureAbilitySlot slot) => slot.AbilityId switch
    {
        PenumbraId => PenumbraHoldSeconds,
        LunarSoulsearId => LunarSoulsearEndDelaySeconds,
        RuinousStarfallId => RuinousStarfallEndDelaySeconds,
        _ => 0,
    };
}
