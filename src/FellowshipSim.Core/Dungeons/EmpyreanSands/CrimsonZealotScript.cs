using FellowshipSim.Core.Engine;

namespace FellowshipSim.Core.Dungeons.EmpyreanSands;

/// <summary>
/// Crimson Zealot (creature 333, in Empyrean Sands, Ruins of Regath, Xul and Scryer's Peak): its Frenzy (ability 2042) is a
/// buff of the enemies, not a hit of the party. A completed cast gives each enemy in combat effect 3058 Frenzy (8 s,
/// <c>DamageScale</c> <c>Multiplicitive</c> 1.2), one stack. Its slot is an <c>Area</c> ability with no target rule, so with
/// no script it applies the buff to the party's members. Logs: Ravenous Brood's Attack median 32,184 without Frenzy and 40,511
/// with it (d1LvbCpBWXRM8Hcm fight 14), 29,598 and 34,815 (GXFz3pZ94aQr2chV fight 3).
/// </summary>
public sealed class CrimsonZealotScript : CreatureScript
{
    /// <summary>Game data: Frenzy, ability 2042.</summary>
    public const int FrenzyId = 2042;

    /// <summary>
    /// Game data: effect 3058 Frenzy, the buff of ability 2042. Logs: 1,124 applications of 1003058 on enemies after 88
    /// completed Frenzy casts in the 7 Empyrean Sands files, 12.8 enemies a cast, none on a player (d1LvbCpBWXRM8Hcm fight 14 and
    /// 7Zmfx9gq6HjvThzc fight 2 among them: a Large Chicken, Crimson Zealots, Ravenous Broods).
    /// </summary>
    public const int FrenzyEffectId = 3058;

    public override int CreatureId => CrimsonZealotGameCreature.ID;

    public override void Begin(EnemyRun run)
    {
        var frenzy = CrimsonZealotGameCreature.Abilities.First(s => s.AbilityId == FrenzyId).Applies.First(e => e.Id == FrenzyEffectId);
        var aura = EnemyActions.AuraOf(frenzy);
        if (aura == null) return;
        run.CastEnded += (r, slot, completed) =>
        {
            if (slot.AbilityId != FrenzyId || !completed) return;
            // One stack, refreshed: the logs have no applybuffstack or refreshbuff of 1003058, each applybuff its removebuff.
            foreach (var enemy in r.Context.ActiveEnemies) enemy.Auras.Apply(aura, r.Now, setStacks: 1);
        };
    }

    /// <summary>Frenzy hits no member: its buff is the enemies'.</summary>
    public override bool Members(EnemyRun run, CreatureAbilitySlot slot, ICollection<PartyMember> members) => slot.AbilityId == FrenzyId;
}
