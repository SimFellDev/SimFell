using FellowshipSim.Core.Engine;

namespace FellowshipSim.Core.Dungeons.CithrelsFall;

/// <summary>
/// Cithrel (creature 170, the game's <c>FK_BossElfDragon</c>), the final boss of Cithrel's Fall: the rules of its AI
/// controller <c>AIBC_FK_BossElfDragon</c> and its abilities' graphs that its slots lack. <c>NOTES.md</c> beside this file
/// has the logs' timeline.
/// <list type="bullet">
/// <item>Draconic Frenzy: as Cithrel's health share falls under <see cref="PhaseSwitchHealthShare"/> in the default phase,
/// the controller enables the Frenzy slot (priority 99, no initial cooldown), which casts as the ability in progress ends.
/// Frenzy's cast end asks for the phase <see cref="EnragedPhase"/> after the ability's end, <see cref="FrenzyEndDelaySeconds"/>
/// later.</item>
/// <item>The Enraged phase gives Cithrel <see cref="EnragedHaste"/> haste, and its slots start their own initial
/// cooldowns (no slot of Cithrel has <see cref="CreatureAbilitySlot.PreserveCooldownBetweenPhases"/>).</item>
/// <item>Bloodhunter's Mark enables Bloodhunt as it activates, and Bloodhunt's slot then casts its initial cooldown later
/// (5.5 s, 4.5 s in Enraged) at the marked members; Bloodhunt's end disables it. From each Mark to Bloodhunt's end, Path to
/// Oblivion is blocked.</item>
/// <item>Breath of Al'zerac, Maelstrom, Bloodhunter's Mark, Bloodhunt and Draconic Frenzy commit as they activate, so their
/// cooldowns run from the cast's start; Path to Oblivion commits at its cast's end.</item>
/// </list>
/// </summary>
public sealed class CithrelScript : CreatureScript
{
    /// <summary>Game data: Breath of Al'zerac, ability 763 (<c>GA_FK_BossElfDragon_KnockbackCone</c>).</summary>
    public const int BreathOfAlzeracId = 763;

    /// <summary>Game data: Path to Oblivion, ability 764 (<c>GA_FK_BossElfDragon_FierySoak</c>).</summary>
    public const int PathToOblivionId = 764;

    /// <summary>Game data: Maelstrom, ability 759 (<c>GA_FK_BossElfDragon_RadialSuckIn</c>).</summary>
    public const int MaelstromId = 759;

    /// <summary>Game data: Bloodhunter's Mark, ability 71 (<c>GA_FK_BossElfDragon_MultiDashTargetingAbility</c>).</summary>
    public const int BloodhuntersMarkId = 71;

    /// <summary>Game data: Bloodhunt, ability 761 (<c>GA_FK_BossElfDragon_MultiDash</c>).</summary>
    public const int BloodhuntId = 761;

    /// <summary>Game data: Draconic Frenzy, ability 765 (<c>GA_FK_BossElfDragon_CastNextPhase</c>).</summary>
    public const int DraconicFrenzyId = 765;

    /// <summary>Game data: the phase Draconic Frenzy changes to, <c>ChangePhase('AIPhase.FK_BossElfDragon.Enraged', AfterAbilityEnded)</c> at <c>GA_FK_BossElfDragon_CastNextPhase</c> ubergraph 234.</summary>
    public const string EnragedPhase = "AIPhase.FK_BossElfDragon.Enraged";

    /// <summary>
    /// <c>AIBC_FK_BossElfDragon.PhaseSwitchHealthFactor</c>, row <c>FK_BossElfDragon.CastNextPhase.PhaseSwitchHealthPercentage</c>:
    /// <c>OnHealthChanged</c> enables Draconic Frenzy when health / max health is under it (ubergraph 1874, 1922), in the
    /// default phase alone (bound at 1411 to 1434). Logs: Cithrel's health is 49.0% to 50.0% at Frenzy's begincast in the 10
    /// Cithrel's Fall fights with Cithrel (Prvc4XmbdHBaVRKy fight 12: 49.0%; qrdKLXWa4yR81gHk fight 2: 50.0%).
    /// </summary>
    public const double PhaseSwitchHealthShare = 0.5;

    /// <summary>
    /// <c>GA_FK_BossElfDragon_CastNextPhase.WaitInAbilityDelay</c>: Frenzy waits 0.7 s after its cast (offset 39) and then ends
    /// (495), and the phase changes at the end. Logs: the Enraged slots' first casts are their initial cooldowns after Frenzy's
    /// cast end plus 0.7 s (Prvc4XmbdHBaVRKy fight 12: cast end 92.6 s, Breath 99.3 s; Fc8v6yWxD14GQMnV fight 19: 99.2 s,
    /// Breath 106.0 s).
    /// </summary>
    public const double FrenzyEndDelaySeconds = 0.7;

    /// <summary>
    /// <c>GA_FK_BossElfDragon_KnockbackCone.KnockbackEndAbilityDelay</c>: Breath waits 2 s after its cast's hit (WaitDelayCR at
    /// ubergraph 1408) before it ends (2907). Logs: Path to Oblivion, ready at 64.2 s, begins at 65.6 s after the Breath of 62.0 s
    /// (Prvc4XmbdHBaVRKy fight 12); ready at 64.2 s, begins at 65.6 s after the Breath of 62.1 s (Fc8v6yWxD14GQMnV fight 19).
    /// </summary>
    public const double BreathEndDelaySeconds = 2.0;

    /// <summary>
    /// <c>GA_FK_BossElfDragon_RadialSuckIn.SuckAnimationLength</c>: Maelstrom ends 2.3 s after its start, or once every pull
    /// ends if that is later (ubergraph 3819 to 4334; the pulls' length is not modeled). UNVERIFIED: Fc8v6yWxD14GQMnV fight 19 has
    /// Bloodhunt 2.5 s after a Maelstrom (181.4 s, 183.9 s), and qrdKLXWa4yR81gHk fight 2 a Mark 2.0 s after one in Enraged (219.3 s,
    /// 221.3 s).
    /// </summary>
    public const double MaelstromEndDelaySeconds = 2.3;

    /// <summary><c>GA_FK_BossElfDragon_MultiDash.InitialChargeDelay</c>: Bloodhunt waits 1.5 s before its first dash. UNVERIFIED.</summary>
    public const double BloodhuntChargeDelaySeconds = 1.5;

    /// <summary><c>GA_FK_BossElfDragon_MultiDash.ArrivalDelay</c>: Bloodhunt waits 0.5 s at each marked member. The dash's travel is not modeled. UNVERIFIED.</summary>
    public const double BloodhuntArrivalDelaySeconds = 0.5;

    /// <summary><c>GA_FK_BossElfDragon_MultiDash.StayInAbilityDelay</c>: Bloodhunt waits 0.7 s after its last dash, then ends. UNVERIFIED.</summary>
    public const double BloodhuntStayDelaySeconds = 0.7;

    /// <summary>
    /// Row <c>FK_BossElfDragon.MarkForDash.NumberOfDashTargets</c>: the members Bloodhunt dashes to. Bloodhunter's Mark marks
    /// one (WP07's pick of a <see cref="CreatureTargetSelection.RandomPreferTagActorSet"/>), and
    /// <c>GA_FK_BossElfDragon_MultiDashPassive</c> marks a random unmarked member while at most one is marked (ubergraph 938 to
    /// 1244). UNVERIFIED: the logs have no Bloodhunt hit by member.
    /// </summary>
    public const int DashTargets = 2;

    /// <summary>
    /// Effect 939 <c>GE_FK_BossElfDragon_EnragedPhaseHasteBuff</c> of the Enraged phase: Haste Additive, row
    /// <c>FK_BossElfDragon.EnragedPhase.HasteBuff.HasteAdded</c>, "Haste increased by 30%". Logs: Path to Oblivion's 3 s cast
    /// takes 2.3 s in Enraged (Prvc4XmbdHBaVRKy fight 12: 104.4 to 106.7 s; Fc8v6yWxD14GQMnV fight 19: 111.0 to 113.3 s).
    /// </summary>
    public const double EnragedHaste = 0.3;

    public override int CreatureId => CithrelGameCreature.ID;

    // The members marked for Bloodhunt since the last Mark.
    private readonly List<PartyMember> _marked = [];

    public override void Begin(EnemyRun run)
    {
        run.AtHealthShare(PhaseSwitchHealthShare, r =>
        {
            if (r.Phase == EnemyActions.DefaultCombatPhase) r.EnableAbility(DraconicFrenzyId);
        });
        run.Enemy.SlotCast += (ctx, _, slot, members) =>
        {
            if (slot.AbilityId != BloodhuntersMarkId) return;
            _marked.Clear();
            _marked.AddRange(members);
            MarkUpTo(run, DashTargets);
        };
        run.CastStarted += (r, slot) =>
        {
            if (slot.AbilityId != BloodhuntersMarkId) return;
            r.EnableAbility(BloodhuntId);
            r.BlockAbility(PathToOblivionId);
        };
        run.CastEnded += (r, slot, completed) =>
        {
            switch (slot.AbilityId)
            {
                case BloodhuntId:
                    _marked.Clear();
                    r.DisableAbility(BloodhuntId);
                    r.UnblockAbility(PathToOblivionId);
                    break;
                case DraconicFrenzyId when completed:
                    r.Haste = EnragedHaste;
                    r.ChangePhase(EnragedPhase);
                    // The phase's entry enables Bloodhunt (AIBC_FK_BossElfDragon OnPhaseChanged, 1575), which casts while a
                    // member is marked (its ShouldBeEnabled), and the Mark's block of Path to Oblivion holds.
                    if (_marked.Count > 0)
                    {
                        r.EnableAbility(BloodhuntId);
                        r.BlockAbility(PathToOblivionId);
                    }
                    break;
            }
        };
    }

    // The passive marks random living unmarked members until count are marked.
    private void MarkUpTo(EnemyRun run, int count)
    {
        var unmarked = run.Party.Where(m => !m.Health.IsDead && !_marked.Contains(m)).ToList();
        while (_marked.Count < count && unmarked.Count > 0)
        {
            int pick = Math.Min(unmarked.Count - 1, (int)(run.Context.PartyRng.NextDouble() * unmarked.Count));
            _marked.Add(unmarked[pick]);
            unmarked.RemoveAt(pick);
        }
    }

    /// <summary>
    /// Maelstrom: every living member (<c>GetSuckInTargets</c>: <c>AcquireTargets_SphereAoe</c> of
    /// <c>FK_BossElfDragon.RadialSuckIn.Range</c> 4000 around Cithrel, alive and not friendly; the party is always within
    /// it). Bloodhunt: the marked members still living.
    /// </summary>
    public override bool Members(EnemyRun run, CreatureAbilitySlot slot, ICollection<PartyMember> members)
    {
        switch (slot.AbilityId)
        {
            case MaelstromId:
                foreach (var member in run.Party) if (!member.Health.IsDead) members.Add(member);
                return true;
            case BloodhuntId:
                foreach (var member in _marked) if (!member.Health.IsDead) members.Add(member);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// <c>K2_CommitAbility</c> before <c>ServerStartCasting</c>: Breath (ubergraph 3898 before 4071), Maelstrom (2858), the
    /// Mark (1118), Bloodhunt (6296) and Frenzy (514 before 552). Path to Oblivion commits from its cast's <c>OnFinished</c>
    /// (1581). Logs: Breath begins each 25.0 s (12.0, 37.0, 62.0, 87.1 s in Prvc4XmbdHBaVRKy fight 12; 12.0, 37.0, 62.1, 87.1 s
    /// in Fc8v6yWxD14GQMnV fight 19), its 1.5 s cast inside the slot's 25 s cooldown.
    /// </summary>
    public override bool CommitsAtCastStart(CreatureAbilitySlot slot) => slot.AbilityId is BreathOfAlzeracId or MaelstromId
        or BloodhuntersMarkId or BloodhuntId or DraconicFrenzyId;

    /// <summary>Game data: Path to Oblivion (Burst), effect 937 of ability 764, the soak circle's hit.</summary>
    public const int PathToOblivionBurstEffectId = 937;

    /// <summary>
    /// Path to Oblivion's Burst (937) divides among the members it hits: <c>BP_FK_BossElfDragon_FierySoak_SoakAOE</c> writes
    /// its <c>GetOverlappingCharacters</c> count as <c>SetByCaller.DamageScale</c> (actor offsets 122 to 276), and 937's
    /// <c>CRIntellectDamageCalculation</c> divides the source's DamageScale by it. The circle's members are the slot's picked
    /// member and the others at <see cref="EnemyAbilityTuning.PathToOblivionHitShare"/>. Logs: every member of
    /// Hzc78X3TFPvMVnhb fight 3 takes 51,669 to 52,144 a cast (4 members). UNVERIFIED in the binary: whether the native count
    /// applies the circle's filter (alive, not friendly).
    /// </summary>
    public override double HitDivisor(CreatureAbilitySlot slot, CreatureAbilityHit hit, int members) =>
        slot.AbilityId == PathToOblivionId && hit.EffectId == PathToOblivionBurstEffectId ? Math.Max(1, members) : 1;

    public override double EndDelaySeconds(CreatureAbilitySlot slot) => slot.AbilityId switch
    {
        BreathOfAlzeracId => BreathEndDelaySeconds,
        MaelstromId => MaelstromEndDelaySeconds,
        DraconicFrenzyId => FrenzyEndDelaySeconds,
        BloodhuntId => BloodhuntChargeDelaySeconds + BloodhuntArrivalDelaySeconds * _marked.Count + BloodhuntStayDelaySeconds,
        _ => 0,
    };
}
