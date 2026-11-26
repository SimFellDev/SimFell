namespace FellowshipSim.Core.Dungeons.EmpyreanSands;

/// <summary>
/// Ruinous Star (creature 264, <c>BP_NPC_UB_BossArchbishop_SpawnOrbs_Orb</c>), Sin-Magir's Ruinous Starfall's summon. Its one
/// slot, Darkstar Ruin (<c>GA_UB_BossArchbishop_SpawnOrbs_Orb_Erupt</c>), begins a 30 s cast as the star spawns. The star's
/// health stops at 1 (<c>OverrideMinHealth(1)</c>, star ubergraph 143), and the ability's health monitor erupts as it reaches
/// it (ubergraph 1830 to 2125): Darkstar Ruin hits every living member with Orb Energy, and the cast never completes. In a
/// dungeon text the star leaves combat at its logged end, so it erupts then (<see cref="EnemyRun.LeftCombat"/>). A star whose
/// cast completes erupts at its end and not again.
/// </summary>
public sealed class RuinousStarScript : CreatureScript
{
    /// <summary>Game data: Darkstar Ruin, ability 455 (<c>GA_UB_BossArchbishop_SpawnOrbs_Orb_Erupt</c>).</summary>
    public const int DarkstarRuinId = 455;

    /// <summary>
    /// A star in combat under this many seconds was never fought, and does not erupt: the dungeon text gives an enemy with no
    /// contact and no death its 0.1 s (<c>DungeonReader</c>). Logs: of the 190 stars of the 7 files, 15 have no event after
    /// their begincast and deal no damage (3 of 20 in dBgbn8wD1RxL7Kma fight 9, 9 of 30 in WcTBrQNX46m9axqP fight 12), and the
    /// first kill is 5.9 s after its star's spawn. A text's line of stars has its stars' mean times, so an unfought star in a
    /// line with fought ones erupts.
    /// </summary>
    public const double UnfoughtSeconds = 1;

    // True once the star erupted.
    private bool _erupted;

    public override int CreatureId => RuinousStarGameCreature.ID;

    public override void Begin(EnemyRun run)
    {
        run.CastEnded += (_, slot, completed) =>
        {
            if (slot.AbilityId == DarkstarRuinId && completed) _erupted = true;
        };
        var spawned = run.Now;
        run.LeftCombat += r =>
        {
            if (_erupted || (r.Now - spawned).TotalSeconds < UnfoughtSeconds) return;
            _erupted = true;
            r.CastNow(DarkstarRuinId);
        };
    }

    /// <summary>
    /// Darkstar Ruin: every living member. <c>ApplyGameplayEffects</c> (offset 447) acquires the not-friendly living characters
    /// in a cylinder of row <c>UB_BossArchbishop.OrbOfDeath.Orb.EruptRadius</c> 150000 around the star. Logs: 140 eruptions with
    /// 3.99 members each in the 7 Empyrean Sands files (dBgbn8wD1RxL7Kma fight 9: 17 of 4 members; GXFz3pZ94aQr2chV fight 3: 32
    /// of 4).
    /// </summary>
    public override bool Members(EnemyRun run, CreatureAbilitySlot slot, ICollection<PartyMember> members)
    {
        if (slot.AbilityId != DarkstarRuinId) return false;
        foreach (var member in run.Party) if (!member.Health.IsDead) members.Add(member);
        return true;
    }
}
