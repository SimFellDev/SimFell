namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 15: "Non-boss enemies have 30% increased Maximum Health." With the setting <c>incoming_damage</c>, each enemy
/// that is no boss has <c>1 + <see cref="MaxHealthMultiplier"/></c> times the health (effect 29, <c>BP_DungeonModifier_StoneSkin</c>:
/// Require ActorTypeTags.Enemy, Ignore ActorTypeTags.Boss and ActorTypeTags.MiniBoss). The explosion on a death hits enemies, so it
/// has no effect on the party.
/// </summary>
public sealed partial class StoneSkin : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    /// <summary>
    /// Game data: row <c>StoneSkin.EnemyBuff.MaxHealthMultiplier</c> of <c>CT_DungeonModifiers</c> (the Codex export has no such
    /// row), the coefficient of effect 29's <c>MaxHealth</c> AddFinal modifier over the enemy's health at its difficulty. The
    /// modifier's flat +1 health is left out.
    /// </summary>
    public const double MaxHealthMultiplier = 0.3;

    internal override void Begin(AffixRun run) =>
        run.EnemyEntered += (_, enemy) =>
        {
            if (!enemy.IsBoss) run.Scale(enemy, 1.0 + MaxHealthMultiplier, 1.0);
        };
}
