namespace FellowshipSim.Core.APL.Debugging;

/// <summary>
/// The hero and the enemies at a decision: resources, buffs, the global cooldown's seconds left (0 when it has ended),
/// cooldowns, variables, each enemy in combat, the hero's health, max health and absorbs, and each party member. A trace
/// saved before the party had health has null for the last four.
/// </summary>
public sealed record AplHeroState(
    IReadOnlyList<AplResourceValue> Resources,
    IReadOnlyList<AplAuraValue> Buffs,
    double GlobalCooldown,
    IReadOnlyList<AplCooldownValue> Cooldowns,
    IReadOnlyList<AplVariableValue> Variables,
    IReadOnlyList<AplEnemyValue> Enemies,
    double? Health = null,
    double? MaxHealth = null,
    double? Absorb = null,
    IReadOnlyList<AplMemberValue>? Members = null);
