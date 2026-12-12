using System.Net;
using System.Text;

namespace FellowshipSim.Reports;

public static class ReportHtml
{
    public static StringBuilder Start(string title, string style)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        html.Append("<title>").Append(WebUtility.HtmlEncode(title)).Append("</title>\n<style>\n").Append(ReportClient.Style).Append('\n').Append(style)
            .Append("</style></head><body><main>\n");
        return html;
    }

    public static string End(StringBuilder html, IEnumerable<EmbeddedReport> reports, bool hidden)
    {
        html.Append("<div id=\"report\"").Append(hidden ? " hidden" : "").Append("></div>\n</main>\n<div class=\"tooltip\" id=\"app-tooltip\" role=\"tooltip\" hidden></div>\n");
        foreach (var (fragment, data) in reports)
        {
            html.Append("<script type=\"application/json\" data-report=\"").Append(WebUtility.HtmlEncode(fragment)).Append("\">").Append(data.ToJson()).Append("</script>\n");
        }
        html.Append("<script>").Append(ReportClient.Script.Replace("</script", "<\\/script", StringComparison.OrdinalIgnoreCase)).Append("</script>\n</body></html>\n");
        return html.ToString();
    }
}
