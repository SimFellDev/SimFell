namespace FellowshipSim.Core.Engine;

internal readonly record struct DungeonFightResult(SimTime End, double TargetSeconds, double BossSeconds, IReadOnlyList<PartyEnemy> Enemies);
