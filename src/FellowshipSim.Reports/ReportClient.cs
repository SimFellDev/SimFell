namespace FellowshipSim.Reports;

public static class ReportClient
{
    public static string Script { get; } = Read("report.js");

    public static string Style { get; } = Read("report.css").Replace("/*$vite$:1*/", "").TrimEnd();

    private static string Read(string name)
    {
        using var stream = typeof(ReportClient).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"FellowshipSim.Reports has no {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
