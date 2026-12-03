namespace FellowshipSim.Core.APL.Debugging;

public sealed record AplEnemyValue(string Name, double? HealthPercent, bool Current, IReadOnlyList<AplAuraValue> Debuffs);
