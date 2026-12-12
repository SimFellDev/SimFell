#:project ../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using FellowshipSim.Engine;

const string Folder = "reports";
const string Profiles = "profiles";
const string Index = "index.html";
const string RecordExtension = ".json";
const string PageExtension = ".html";
const string Title = "Sim results";
const string App = "https://simfelldev.github.io/";
const string Features = App + "features/";
const string Repository = "https://github.com/SimFellDev/SimFell";
const string Documentation = Repository + "/blob/main/docs/SIMULATING.md";
const string Issues = Repository + "/issues";
const string ProfilesFolder = Repository + "/tree/main/" + Profiles;
const string FellowshipLogs = "https://www.fellowshiplogs.com";
const string Style = """
  :root {
    color-scheme: dark;
    --bg: #000000;
    --text: #ecedee;
    --muted: #a1a1aa;
    --border: #27272a;
    --gold: #d4af6e;
    --header: #0f0f11;
    --accent: #b08e58;
    --selected: #1c1810;
    --heading-font: Cinzel, Georgia, serif;
    --body-font: Inter, "Segoe UI", Arial, sans-serif;
  }
  body {
    margin: 0;
    background: var(--bg);
    color: var(--text);
    font-family: var(--body-font);
    font-size: 16px;
    line-height: 1.6;
  }
  .page {
    max-width: 960px;
    margin: 0 auto;
    padding-block: 40px 60px;
    padding-left: max(16px, env(safe-area-inset-left, 0px));
    padding-right: max(16px, env(safe-area-inset-right, 0px));
  }
  h1, h2, h3 { font-family: var(--heading-font); color: var(--gold); text-wrap: balance; }
  h1 { font-size: 2.4rem; margin: 0 0 8px; }
  h2 { font-size: 1.35rem; margin: 36px 0 8px; border-bottom: 1px solid var(--border); padding-bottom: 6px; }
  h3 { font-size: 1.1rem; margin: 20px 0 0; }
  h4 { margin: 10px 0 4px; color: var(--muted); font-size: 12px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; }
  p { margin: 0 0 12px; }
  .intro { color: var(--muted); font-size: 1.05rem; }
  ul { margin: 0; padding-left: 22px; }
  li { margin-bottom: 6px; }
  li::marker { color: var(--gold); }
  a { color: var(--gold); }
  .page a { overflow-wrap: anywhere; }
  a:focus-visible { outline: 2px solid var(--gold); outline-offset: 2px; }
  .results { margin-top: 44px; }
  .meta { color: var(--muted); font-size: 0.9rem; }
  .meta span { display: inline-block; }
  .meta span + span::before { content: "\00b7"; padding: 0 8px; }
  code { font-family: ui-monospace, Consolas, monospace; font-size: 0.9em; color: var(--gold); }
  body::before { content: ""; position: fixed; inset: 0 0 auto; height: env(safe-area-inset-top, 0px); z-index: 10; background: var(--header); }
  .top {
    position: sticky;
    top: env(safe-area-inset-top, 0px);
    z-index: 15;
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 12px 32px;
    padding-block: 14px;
    padding-left: max(32px, env(safe-area-inset-left, 0px));
    padding-right: max(32px, env(safe-area-inset-right, 0px));
    background: var(--header);
    border-bottom: 1px solid var(--border);
  }
  .brand { display: flex; flex-direction: column; text-decoration: none; }
  .name { font-family: var(--heading-font); font-size: 22px; font-weight: 700; letter-spacing: 0.06em; line-height: 1.2; }
  .white { color: #fff; }
  .tagline { color: var(--muted); font-size: 10px; letter-spacing: 0.18em; text-transform: uppercase; }
  .nav { display: flex; flex-wrap: wrap; gap: 4px; flex: 1; }
  .nav a {
    padding: 10px 16px;
    border: 1px solid transparent;
    border-radius: 6px;
    color: var(--muted);
    font-size: 12px;
    font-weight: 600;
    letter-spacing: 0.08em;
    text-transform: uppercase;
    text-decoration: none;
  }
  .nav a:hover { color: var(--text); }
  .open {
    padding: 8px 14px;
    border: 1px solid var(--accent);
    border-radius: 6px;
    color: var(--gold);
    font-size: 13px;
    font-weight: 600;
    text-decoration: none;
  }
  .open:hover { background: var(--selected); }
  @media (max-width: 760px) {
    .nav { order: 3; flex-basis: 100%; margin-inline: -16px; }
    .open { margin-left: auto; }
  }
  @media (max-width: 600px) {
    .top {
      padding-block: 12px;
      padding-left: max(16px, env(safe-area-inset-left, 0px));
      padding-right: max(16px, env(safe-area-inset-right, 0px));
    }
    .nav { margin-inline: -12px; }
    .nav a { padding: 10px 12px; }
  }

""";

var inv = CultureInfo.InvariantCulture;
if (args.Length != 1) throw new ArgumentException("Usage: dotnet run tools/reports-index.cs -- <the site's folder>");
var root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
var site = Path.GetFullPath(args[0]);
var siteReports = Path.Combine(site, Folder);
if (Directory.Exists(siteReports)) throw new InvalidOperationException($"{siteReports} exists: the site's folder has its {Folder}/ folder already.");

var reportsFolder = Path.Combine(root, Folder);
if (!Directory.Exists(reportsFolder)) throw new InvalidOperationException($"{reportsFolder} does not exist: tools/write-reports.sh writes it.");
if (Directory.GetDirectories(reportsFolder).FirstOrDefault() is { } folder) throw new InvalidOperationException($"{folder} is a folder in {Folder}/.");
string[] files = [.. Directory.GetFiles(reportsFolder).Select(f => $"{Folder}/{Path.GetFileName(f)}").Order(StringComparer.Ordinal)];
var records = files.Where(f => f.EndsWith(RecordExtension, StringComparison.Ordinal)).ToList();
if (records.Count == 0) throw new InvalidOperationException($"{Folder}/ has no {RecordExtension} file.");
var pages = records.Select(r => r[..^RecordExtension.Length] + PageExtension).ToList();
if (pages.Except(files).FirstOrDefault() is { } missing) throw new InvalidOperationException($"{missing} does not exist.");
if (files.Except(records).Except(pages).FirstOrDefault() is { } other) throw new InvalidOperationException($"{other} is no report's {PageExtension} or {RecordExtension} file.");
if (pages.Contains($"{Folder}/{Index}")) throw new InvalidOperationException($"{Folder}/{Index} has the landing page's name.");

var reports = new List<NamedReport>();
foreach (var record in records)
{
    var name = record[(Folder.Length + 1)..^RecordExtension.Length];
    var report = JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(Path.Combine(root, record)), JsonSerializerOptions.Web)
        ?? throw new InvalidOperationException($"{record} has no report.");
    var profiles = Path.Combine(root, Profiles, name);
    if (!Directory.Exists(profiles)) throw new InvalidOperationException($"{Profiles}/ has no {name} folder.");
    var profileNames = Directory.GetFiles(profiles).Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal);
    if (!profileNames.SequenceEqual(report.Rows.Select(r => r.ProfileName).Order(StringComparer.Ordinal)))
        throw new InvalidOperationException($"{record} has no row for each file of {Profiles}/{name}/.");
    reports.Add(new NamedReport(name, report));

    var copy = Path.Combine(siteReports, name + PageExtension);
    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
    File.Copy(Path.Combine(root, Folder, name + PageExtension), copy);
}

var results = new StringBuilder();
foreach (var patch in reports.GroupBy(r => r.Report.Patch).OrderByDescending(g => g.Key.Released).ThenByDescending(g => g.Key.Name, StringComparer.Ordinal))
{
    results.Append("    <h3>Patch ").Append(Encode(patch.Key.Name)).Append("</h3>\n");
    foreach (var (name, report) in patch.OrderByDescending(r => r.Report.CreatedAt).ThenBy(r => r.Name, StringComparer.Ordinal))
    {
        var head = SimProfileReportHead.Of(report);
        var created = report.CreatedAt.ToUniversalTime();
        results.Append("    <h4>").Append(Encode(name)).Append("</h4>\n    <ul>\n      <li><a href=\"").Append(Encode(Address(name + PageExtension))).Append("\">")
            .Append(Encode(string.Join(", ", [Heroes(report), .. head.Fight]))).Append("</a>\n        <div class=\"meta\">");
        if (head.Iterations is { } iterations) results.Append("<span>").Append(Encode($"{iterations.ToString("N0", inv)} iterations")).Append("</span>");
        results.Append("<span><time datetime=\"").Append(created.ToString("yyyy-MM-dd", inv)).Append("\">").Append(Encode(created.ToString("d MMMM yyyy", inv)))
            .Append("</time></span></div></li>\n    </ul>\n");
    }
}

var newest = reports.OrderByDescending(r => r.Report.Patch.Released).ThenByDescending(r => r.Report.CreatedAt).First().Name;
File.WriteAllText(Path.Combine(siteReports, Index), Page("", $"""
  <h1>Welcome</h1>
  <p class="intro">SimFell is a combat simulator for <i>Fellowship</i>. It models each hero's abilities, talents and gear, and checks its results against combat logs from <a href="{FellowshipLogs}">FellowshipLogs</a>.</p>
  <p>The sim results of a patch have a profile of every hero on the same dungeon, with charts of their damage, healing and damage taken per second. Each link names its report's heroes and fight.</p>
  <p>Each report's profiles are in the repository's <a href="{ProfilesFolder}"><code>{Profiles}/</code></a> folder under the report's name, so <a href="{ProfilesFolder}/{Encode(Address(newest))}"><code>{Profiles}/{Encode(newest)}/</code></a> has the profiles of the <code>{Encode(newest)}</code> report.</p>
  <p>Open an <a href="{Issues}">issue</a> about a profile or a number that looks wrong.</p>

  <section class="results">
    <h2>{Title}</h2>
{results}  </section>

"""));
File.WriteAllText(Path.Combine(site, Index), Page($"<meta http-equiv=\"refresh\" content=\"0; url={Folder}/\">\n", $"""
  <h1>{Title}</h1>
  <p><a href="{Folder}/">{Title}</a></p>

"""));

Console.WriteLine($"{site}: {Index}, and {Folder}/{Index} with {Count(reports.Count, "report", "reports")}");

string Page(string head, string body) => $"""
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
{head}<title>SimFell {Title}</title>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Cinzel:wght@600;700&family=Inter:wght@400;600&display=swap">
<style>
{Style}</style>
</head>
<body>

<header class="top">
  <a class="brand" href="{App}">
    <span class="name"><span class="white">SIM</span><span class="gold">FELL</span></span>
    <span class="tagline">Fellowship simulator</span>
  </a>
  <nav class="nav" aria-label="SimFell">
    <a href="{Features}">Features</a>
    <a href="{Documentation}">Docs</a>
    <a href="{Issues}">Issues</a>
    <a href="{Repository}">Source</a>
  </nav>
  <a class="open" href="{App}">Open SimFell</a>
</header>

<div class="page">
{body}</div>
</body>
</html>

""";

string Heroes(SimProfileReport report)
{
    var heroes = report.Rows.Select(r => r.Hero).Distinct(StringComparer.Ordinal).Count();
    var count = Count(heroes, "hero", "heroes");
    return heroes == report.Rows.Count ? count : $"{Count(report.Rows.Count, "profile", "profiles")} of {count}";
}

string Count(int number, string one, string many) => $"{number.ToString("N0", inv)} {(number == 1 ? one : many)}";

static string Address(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

static string Encode(string text) => WebUtility.HtmlEncode(text);

partial class Program
{
    readonly record struct NamedReport(string Name, SimProfileReport Report);
}
