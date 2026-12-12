namespace FellowshipSim.Core.Dungeons.Affixes;

internal readonly record struct AffixSpawn(string Name, double HitPoints, double Seconds, bool Priority, double Spirit);
