namespace FellowshipSim.Engine.BulkSim;

public sealed record BulkSimReport(GamePatch Patch, DateTime CreatedAt, IReadOnlyList<BulkSimRow> Rows)
{
    public bool SharesHero(BulkSimRow row) => Rows.Count(r => r.Hero == row.Hero) > 1;

    public string LabelOf(BulkSimRow row) => SharesHero(row) ? $"{row.Hero} ({row.ProfileName})" : row.Hero;
}
