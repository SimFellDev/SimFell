using System.Net;
using System.Text;

namespace FellowshipSim.Reports;

public static class ReportHtml
{
    public static StringBuilder Start(string title, string style)
    {
        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        sb.Append("<title>").Append(WebUtility.HtmlEncode(title)).Append("</title>\n<style>\n").Append(ReportClient.Style).Append('\n').Append(style)
            .Append("</style></head><body><main>\n");
        return sb;
    }

    public static string End(StringBuilder sb, IEnumerable<(string Key, SimReportData Data)> reports, bool hidden)
    {
        sb.Append("<div id=\"report\"").Append(hidden ? " hidden" : "").Append("></div>\n</main>\n<div class=\"tooltip\" id=\"app-tooltip\" role=\"tooltip\" hidden></div>\n");
        foreach (var (key, data) in reports)
        {
            sb.Append("<script type=\"application/json\" data-report=\"").Append(WebUtility.HtmlEncode(key)).Append("\">").Append(data.ToJson()).Append("</script>\n");
        }
        sb.Append("<script>").Append(ReportClient.Script.Replace("</script", "<\\/script", StringComparison.OrdinalIgnoreCase)).Append("</script>\n</body></html>\n");
        return sb.ToString();
    }
}
