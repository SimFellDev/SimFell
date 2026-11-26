using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// The implicit dungeon modifier <c>GA_DungeonModifier_HolyTrinityNerf</c> (ability 2260), in every dungeon run. With the setting
/// <c>incoming_damage</c> and <see cref="MinHeroes"/> or more members in the party, each enemy, bosses included, has its
/// maximum health scaled by the party's tanks (<see cref="EnemyHealthByTanks"/>, effect 3196) and its primary stats scaled by the
/// party's DPS heroes (<see cref="EnemyPrimaryStatByDpsHeroes"/>, effect 3197). A hit's damage is its coefficient times the
/// primary stat, so the second scale is a damage scale. The standard party (one tank, one healer, two DPS heroes) has both
/// at 1. The players' damage and healing rows, the no tank, no healer and healers' debuff rows are not an enemy's health or
/// damage and are not applied. The counts are taken once, as the party's members enter.
/// </summary>
internal static class HolyTrinityNerf
{
    /// <summary>Game data: <c>GA_DungeonModifier_HolyTrinityNerf</c>, <c>ApplyAppropriateBuff</c> offset 153: <c>Heroes.Length &gt;= 4</c>.</summary>
    public const int MinHeroes = 4;

    /// <summary>Game data: rows <c>HolyTrinityNerf.EnemyHealthModifier.Level0..4.Multiplier</c> by the party's tanks, effect 3196 (<c>MaxHealth</c> MultiplyCompound).</summary>
    public static readonly IReadOnlyList<double> EnemyHealthByTanks =
    [
        PartyScaling.EnemyHealthModifierLevel0Multiplier, PartyScaling.EnemyHealthModifierLevel1Multiplier,
        PartyScaling.EnemyHealthModifierLevel2Multiplier, PartyScaling.EnemyHealthModifierLevel3Multiplier,
        PartyScaling.EnemyHealthModifierLevel4Multiplier,
    ];

    /// <summary>Game data: rows <c>HolyTrinityNerf.EnemyPrimaryStatModifier.Level0..4.Multiplier</c> by the party's DPS heroes, effect 3197 (Strength, Agility and Intellect MultiplyCompound).</summary>
    public static readonly IReadOnlyList<double> EnemyPrimaryStatByDpsHeroes =
    [
        PartyScaling.EnemyPrimaryStatModifierLevel0Multiplier, PartyScaling.EnemyPrimaryStatModifierLevel1Multiplier,
        PartyScaling.EnemyPrimaryStatModifierLevel2Multiplier, PartyScaling.EnemyPrimaryStatModifierLevel3Multiplier,
        PartyScaling.EnemyPrimaryStatModifierLevel4Multiplier,
    ];

    /// <summary>The health and damage scales of a party of <paramref name="members"/>; (1, 1) with fewer than <see cref="MinHeroes"/>.</summary>
    public static (double Health, double Damage) Scales(IEnumerable<PartyMember> members)
    {
        var party = members.ToList();
        if (party.Count < MinHeroes) return (1.0, 1.0);
        int tanks = party.Count(m => m.Spec.Role == Role.Tank), dps = party.Count(m => m.Spec.Role == Role.Dps);
        // The game's switch has no row above 4; the last row stands for a larger count.
        return (EnemyHealthByTanks[Math.Min(tanks, 4)], EnemyPrimaryStatByDpsHeroes[Math.Min(dps, 4)]);
    }

    public static void Begin(AffixRun run)
    {
        if (!run.IncomingDamage) return;
        var (health, damage) = Scales(run.Context.Party);
        if (health == 1.0 && damage == 1.0) return;
        run.EnemyEntered += (_, enemy) => run.Scale(enemy, health, damage);
    }
}
