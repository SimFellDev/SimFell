using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 12: "Several enemies in each dungeon are empowered, gaining +100% Health and +150% Power." An empowered enemy
/// (<see cref="Empower"/>) has effect 46: <see cref="MaxHealthMultiplier"/> more health and <see cref="OutgoingDamageScale"/>
/// times the damage. The game chooses the enemies by a tag the level's placements carry (210 tagged placements in the level
/// packages); a dungeon's text has no such tag, so a fight empowers none by itself.
/// </summary>
public sealed partial class EmpoweredMinions : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    /// <summary>
    /// Game data: row <c>EmpoweredMinions.EnemyBuff.MaxHealthMultiplier</c> of <c>CT_DungeonModifiers</c> (the Codex export has no
    /// such row): effect 46's <c>MaxHealth</c> AddFinal over the enemy's health at its difficulty.
    /// </summary>
    public const double MaxHealthMultiplier = 1.0;

    /// <summary>
    /// Game data: row <c>EmpoweredMinions.EnemyBuff.OutgoingDamageScale</c>, the multiplier of effect 46's Agility and Intellect. Its
    /// Strength is 2.5 times (the row's 1.5 plus 1); the engine takes the row.
    /// </summary>
    public const double OutgoingDamageScale = DungeonModifierScales.EmpoweredMinionsEnemyBuffOutgoingDamageScale;

    internal override void Begin(AffixRun run) { }

    /// <summary>
    /// Empowers <paramref name="enemy"/> in a fight with the setting <c>incoming_damage</c>
    /// (<paramref name="incomingDamage"/>): its health and damage change.
    /// </summary>
    public static void Empower(EnemyTarget enemy, bool incomingDamage)
    {
        if (!incomingDamage) return;
        enemy.MaxHealth *= 1.0 + MaxHealthMultiplier;
        enemy.DamageScales.Add(OutgoingDamageScale);
    }
}
