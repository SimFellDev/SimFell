using System.Net;
using System.Text;

namespace FellowshipSim.Reports;

public static class ReportHtml
{
    public const string OverviewStyle = """
main{max-width:1180px;margin:0 auto;padding:24px 16px 64px}
main:has(>#report:not([hidden])){max-width:min(1500px,100%)}
#overview{
h1,h2,h3{font-family:var(--heading-font);color:var(--heading);letter-spacing:.04em}h1{font-size:24px;margin:0 0 6px}h2{font-size:17px;margin:36px 0 12px}
.meta{margin:0;color:var(--muted);font-size:14px}.meta span+span::before{content:"\00b7";padding:0 8px}
.meta span{display:inline-block}
section{background:var(--surface);border:1px solid var(--border);border-radius:12px;padding:4px 16px 16px;margin-top:20px}
section>h2{margin:14px 0 12px}
table{border-collapse:collapse;width:100%;font-size:14px;font-variant-numeric:tabular-nums}
th,td{text-align:left;padding:8px 10px;border-bottom:1px solid #1e1e22;vertical-align:middle}
th{font-size:11px;color:var(--muted);font-weight:600;letter-spacing:.06em;text-transform:uppercase;border-bottom-color:var(--border);white-space:nowrap}
td.num,th.num{text-align:right;white-space:nowrap}
.margin{color:var(--muted)}
@media (max-width:720px){
section{padding:4px 12px 12px}
}
}
@media (max-width:720px){main{padding:16px 10px 48px}}

""";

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
