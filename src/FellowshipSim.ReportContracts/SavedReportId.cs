namespace FellowshipSim.ReportContracts;

public static class SavedReportId
{
    private const string Format = "N";

    public static bool IsValid(string? id) => Guid.TryParseExact(id, Format, out var parsed) && parsed.ToString(Format) == id;
}
