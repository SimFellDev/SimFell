using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 8: "Blood Shards erupt from dying enemies, dealing 0.7% of their maximum health in damage to all heroes." With the
/// setting <c>incoming_damage</c>, each enemy that is no boss deals <see cref="Constants.DamageMaxHealthFactor"/> of its maximum
/// health to each living member as it dies (ability 148, effect 57, preset EnemyMagicalDirect, the difficulty scale overridden to
/// 1). The game computes the health from the enemy's base attributes at the difficulty (<c>GetMaxHealthAtDifficulty</c>, formula
/// not read); a sim takes the enemy's maximum health. The shard's travel time and Imbued Blood on the hero are not modelled.
/// </summary>
public sealed partial class BloodShards : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    /// <summary>The name of the shards' hit.</summary>
    public const string EruptName = "Blood Shards: Erupt";

    internal override void Begin(AffixRun run)
    {
        if (!run.IncomingDamage) return;
        run.Context.EnemyDemising += (_, enemy) =>
        {
            if (enemy.IsBoss) return;
            double amount = Constants.DamageMaxHealthFactor * enemy.MaxHealth;
            foreach (var member in run.Living.ToList())
            {
                run.Hit(member, AffixAbilityId, EruptName, amount, EffectCalculationPresets.EnemyMagicalDirect, difficultyScale: false);
            }
        };
    }
}
