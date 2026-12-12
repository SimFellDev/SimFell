namespace FellowshipSim.Reports;

public static class SimReportWriter
{
    private const string Style = "main{max-width:1500px;margin:0 auto;padding:24px 16px 64px}\n";

    public static string Render(SimReportData data) => ReportHtml.End(ReportHtml.Start(data.Title, Style), [new EmbeddedReport("", data)], hidden: false);
}
