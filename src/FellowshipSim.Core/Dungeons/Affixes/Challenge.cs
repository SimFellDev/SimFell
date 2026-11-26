using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 10: "Non-boss enemies deal 10% more damage and have 10% more health." With the setting
/// <c>incoming_damage</c>, each enemy that is no boss has <see cref="HealthScale"/> times the health and
/// <see cref="DamageScale"/> times the damage (effect 24, <c>BP_Ascension_EnemyBoost</c>: Require ActorTypeTags.Enemy, Ignore
/// ActorTypeTags.Boss).
/// </summary>
public sealed partial class Challenge : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    /// <summary>
    /// Game data: effect 24's <c>DifficultyHealthScale</c> modifier (MultiplyCompound). The asset reads row
    /// <c>Challenge.EnemyBoost.DamageScaler</c> for it and row <c>Challenge.EnemyBoost.HealthScaler</c> for the damage; both are 1.1.
    /// </summary>
    public const double HealthScale = DungeonModifierScales.ChallengeEnemyBoostDamageScaler;

    /// <summary>Game data: effect 24's <c>DifficultyDamageScale</c> modifier (MultiplyCompound), row <c>Challenge.EnemyBoost.HealthScaler</c>.</summary>
    public const double DamageScale = DungeonModifierScales.ChallengeEnemyBoostHealthScaler;

    internal override void Begin(AffixRun run) =>
        run.EnemyEntered += (_, enemy) =>
        {
            if (!enemy.IsBoss) run.Scale(enemy, HealthScale, DamageScale);
        };
}
