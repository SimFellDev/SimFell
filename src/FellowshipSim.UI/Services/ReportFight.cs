namespace FellowshipSim.UI.Services;

public sealed record ReportFight(int Id, string Name, bool Kill, double DurationSeconds, IReadOnlyList<FightPlayer> Players);
