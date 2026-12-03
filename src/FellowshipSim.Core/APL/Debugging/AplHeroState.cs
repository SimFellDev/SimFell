namespace FellowshipSim.Core.APL.Debugging;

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
