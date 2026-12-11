#:property PublishAot=false

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;

const string Folder = "reports";
const string Index = "index.html";
const string Title = "Sim results";
const string Style = """
@import url("https://fonts.googleapis.com/css2?family=Cinzel:wght@600;700&family=Inter:wght@400;500;600;700&display=swap");
:root{color-scheme:dark;--bg:#000000;--surface:#121215;--text:#ecedee;--muted:#a1a1aa;--border:#27272a;--row-line:#1e1e22;--heading:#d4af6e;--heading-font:Cinzel, Georgia, serif}
*{box-sizing:border-box}html,body{overflow-x:clip}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.5 Inter,system-ui,-apple-system,"Segoe UI",Roboto,sans-serif}
main{max-width:1180px;margin:0 auto;padding:24px 16px 64px}
h1{font-family:var(--heading-font);color:var(--heading);letter-spacing:.04em;font-size:24px;margin:0 0 6px}
a{color:var(--heading)}
section{background:var(--surface);border:1px solid var(--border);border-radius:12px;padding:4px 16px;margin-top:20px}
table{border-collapse:collapse;width:100%;font-size:14px;font-variant-numeric:tabular-nums}
th,td{text-align:left;padding:8px 10px;border-bottom:1px solid var(--row-line);vertical-align:middle;white-space:nowrap}
th{font-size:11px;color:var(--muted);font-weight:600;letter-spacing:.06em;text-transform:uppercase;border-bottom-color:var(--border)}
tbody tr:last-child td{border-bottom:none}
th.name,td.name{width:100%;white-space:normal;overflow-wrap:anywhere}
td.num,th.num{text-align:right}
@media (max-width:720px){
main{padding:16px 10px 48px}section{padding:0 12px}
table,tbody,tr,td{display:block}thead{display:none}
tr{padding:10px 0;border-bottom:1px solid var(--row-line)}tr:last-child{border-bottom:none}
td{padding:2px 0;border:none}
td[data-label]{display:flex;align-items:baseline;justify-content:flex-end}
td[data-label]::before{content:attr(data-label);flex:none;margin-right:auto;padding-right:8px;color:var(--muted);font-size:12px;text-transform:uppercase;letter-spacing:.06em;font-weight:600}
td.name{font-weight:600;padding-bottom:6px}
}
""";

if (args.Length != 1) throw new ArgumentException("Usage: dotnet run tools/reports-index.cs -- <the site's folder>");
string root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
string site = Path.GetFullPath(args[0]);
string listing = Path.Combine(site, Folder);
if (Directory.Exists(listing)) throw new InvalidOperationException($"{listing} exists: the site's folder has its {Folder}/ folder already.");

string[] files = [.. Git("ls-files", "-z", "--", Folder).Split('\0', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];
if (files.Length == 0) throw new InvalidOperationException($"{Folder}/ has no committed file.");

var rows = new StringBuilder();
foreach (string file in files)
{
    string name = file[(Folder.Length + 1)..];
    if (name == Index) throw new InvalidOperationException($"{file} has the listing page's name.");
    string committed = Git("log", "-1", "--format=%cI", "--", file).Trim();
    if (committed.Length == 0) throw new InvalidOperationException($"{file} has no commit.");
    var date = DateTimeOffset.Parse(committed, CultureInfo.InvariantCulture).ToUniversalTime();

    string copy = Path.Combine(listing, name);
    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
    File.Copy(Path.Combine(root, file), copy);

    rows.Append("<tr><td class=\"name\"><a href=\"").Append(E(string.Join('/', name.Split('/').Select(Uri.EscapeDataString)))).Append("\">").Append(E(name)).Append("</a></td>");
    rows.Append("<td data-label=\"Last commit\"><time datetime=\"").Append(date.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append("\">")
        .Append(date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(" UTC</time></td>");
    rows.Append("<td class=\"num\" data-label=\"Size\">").Append(Size(new FileInfo(copy).Length)).Append("</td></tr>\n");
}

File.WriteAllText(Path.Combine(listing, Index), Page("",
    "<section><table><thead><tr><th class=\"name\">Name</th><th>Last commit</th><th class=\"num\">Size</th></tr></thead><tbody>\n" + rows + "</tbody></table></section>\n"));
File.WriteAllText(Path.Combine(site, Index), Page($"<meta http-equiv=\"refresh\" content=\"0; url={Folder}/\">\n",
    $"<p><a href=\"{Folder}/\">{Folder}/</a></p>\n"));

Console.WriteLine($"{site}: {Index}, and {Folder}/{Index} with {files.Length} files");

string Page(string head, string body) =>
    "<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n" + head +
    $"<title>{Title}</title>\n<style>\n{Style}</style></head><body><main>\n<header><h1>{Title}</h1></header>\n{body}</main></body></html>\n";

string Git(params string[] arguments)
{
    var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, WorkingDirectory = root, StandardOutputEncoding = Encoding.UTF8 };
    foreach (string argument in arguments) start.ArgumentList.Add(argument);
    using var git = Process.Start(start) ?? throw new InvalidOperationException("git did not start.");
    string output = git.StandardOutput.ReadToEnd();
    git.WaitForExit();
    if (git.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', arguments)} exited with {git.ExitCode}.");
    return output;
}

static string Size(long bytes) => bytes switch
{
    < 1024 => $"{bytes.ToString(CultureInfo.InvariantCulture)} B",
    < 1024 * 1024 => $"{(bytes / 1024d).ToString("0.#", CultureInfo.InvariantCulture)} KB",
    _ => $"{(bytes / (1024d * 1024)).ToString("0.#", CultureInfo.InvariantCulture)} MB",
};

static string E(string text) => WebUtility.HtmlEncode(text);
