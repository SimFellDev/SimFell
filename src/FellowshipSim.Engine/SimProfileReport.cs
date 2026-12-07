namespace FellowshipSim.Engine;

public sealed record SimProfileReport(GamePatch Patch, DateTime CreatedAt, IReadOnlyList<SimProfileReportRow> Rows)
{
    public bool SharesHero(SimProfileReportRow row) => Rows.Count(r => r.Hero == row.Hero) > 1;

    public string LabelOf(SimProfileReportRow row) => SharesHero(row) ? $"{row.Hero} ({row.ProfileName})" : row.Hero;
}
