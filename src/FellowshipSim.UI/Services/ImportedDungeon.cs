using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.UI.Services;

public readonly record struct ImportedDungeon(DungeonProfile Dungeon, bool CurrentPatch);
