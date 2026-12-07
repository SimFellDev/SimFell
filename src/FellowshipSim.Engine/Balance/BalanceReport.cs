using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Engine.Balance;

public sealed record BalanceReport(GamePatch Patch, DateTime CreatedAt, DungeonProfile Dungeon, BalanceSettings Settings, IReadOnlyList<BalanceRow> Rows);
