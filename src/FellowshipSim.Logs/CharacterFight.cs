namespace FellowshipSim.Logs;

public sealed record CharacterFight(
    string ReportCode, long ReportStartTime, int? LogVersion, int FightId, string FightName, bool Kill, double DurationSeconds,
    double EndTime, ReportPlayer Player);
