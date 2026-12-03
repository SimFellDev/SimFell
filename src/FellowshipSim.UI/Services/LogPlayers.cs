using FellowshipSim.UI.Replay;

namespace FellowshipSim.UI.Services;

public sealed record LogPlayers(IReadOnlyList<PickedPlayer> Players, FellowshipSim.Logs.CharacterLink? Character);
