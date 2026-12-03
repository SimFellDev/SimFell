using FellowshipSim.UI.Services;

namespace FellowshipSim.UI.Replay;

public sealed record PickedPlayer(string ReportCode, ReportFight Fight, FightPlayer Player, bool CurrentPatch = true);
