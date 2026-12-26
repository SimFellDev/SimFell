using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine;
using FellowshipSim.Reports;
using Xunit;

namespace FellowshipSim.Tests;

public class SimProfileReportWriterTests
{
    private static readonly SimProfileReport Report = JsonSerializer.Deserialize<SimProfileReport>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sim-profile-report.json")), JsonSerializerOptions.Web)!;

    private static readonly string Html = SimProfileReportFixture.Render(Report);

    private static string Section(string id)
    {
        var match = Regex.Match(Html, $"<section id=\"{id}\">(.*?)</section>", RegexOptions.Singleline);
        Assert.True(match.Success, $"no section {id}");
        return match.Groups[1].Value;
    }

    private static List<List<string>> BarGroups(string id) =>
        Regex.Matches(Section(id), "<ol class=\"bars\"[^>]*>(.*?)</ol>", RegexOptions.Singleline)
            .Select(ol => Regex.Matches(ol.Groups[1].Value, "<li class=\"bar\" data-hero=\"([^\"]*)\"")
                .Select(li => WebUtility.HtmlDecode(li.Groups[1].Value)).ToList())
            .ToList();

    private static string Value(double value) => value.ToString("N0", CultureInfo.InvariantCulture);

    [Fact]
    public void TheStyleHasNoComment() =>
        Assert.All(Regex.Matches(Html, "<style>(.*?)</style>", RegexOptions.Singleline), s => Assert.DoesNotContain("/*", s.Value));

    [Fact]
    public void DpsChartHasABarForEveryRowHighestFirst()
    {
        var groups = BarGroups("dps");
        Assert.Single(groups);
        Assert.Equal(Report.Rows.OrderByDescending(r => r.Dps).Select(r => r.Hero), groups[0]);
    }

    [Fact]
    public void HpsChartHasAHealerGroupAndATankGroupHighestFirst()
    {
        var groups = BarGroups("hps");
        Assert.Equal(2, groups.Count);
        Assert.Equal(Report.Rows.Where(r => r.Role == Role.Healer).OrderByDescending(r => r.Hps).Select(r => r.Hero), groups[0]);
        Assert.Equal(Report.Rows.Where(r => r.Role == Role.Tank).OrderByDescending(r => r.Hps).Select(r => r.Hero), groups[1]);
        var section = Section("hps");
        Assert.True(section.IndexOf("<h3>Healers</h3>", StringComparison.Ordinal) < section.IndexOf("<h3>Tanks</h3>", StringComparison.Ordinal));
    }

    [Fact]
    public void DtpsChartHasABarForEachTankLowestFirst()
    {
        var groups = BarGroups("dtps");
        Assert.Single(groups);
        Assert.Equal(Report.Rows.Where(r => r.Role == Role.Tank).OrderBy(r => r.Dtps).Select(r => r.Hero), groups[0]);
    }

    [Fact]
    public void EachChartScalesToItsHighestValue()
    {
        foreach (var id in new[] { "dps", "hps", "dtps" })
        {
            var ratios = Regex.Matches(Section(id), @"width:calc\(\(100% - 4\.5em\) \* ([0-9.]+)\)")
                .Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
            Assert.NotEmpty(ratios);
            Assert.Equal(1, ratios.Max());
        }
    }

    [Fact]
    public void BarsHaveTheHeroColorAndValue()
    {
        var section = Section("dps");
        foreach (var row in Report.Rows)
        {
            var bar = Regex.Match(section, $"<li class=\"bar\" data-hero=\"{row.Hero}\"[^>]*>(.*?)</li>", RegexOptions.Singleline).Groups[1].Value;
            Assert.Contains($"background:#{row.Color}", bar);
            Assert.Contains($"<span class=\"value\">{Value(row.Dps)}</span>", bar);
            Assert.Contains($"<span class=\"name\">{row.Hero}</span>", bar);
            Assert.Contains($"src=\"{row.Portrait}\"", bar);
        }
    }

    [Fact]
    public void ProfileTableHasARowForEachRow()
    {
        var table = Section("profiles");
        foreach (var row in Report.Rows)
        {
            var cells = Regex.Match(table, $"<tr class=\"hero-row\" data-hero=\"{row.Hero}\"[^>]*>(.*?)</tr>", RegexOptions.Singleline).Groups[1].Value;
            Assert.Contains($"{Value(row.Dps)} <span class=\"margin\">± {Value(row.DpsMargin)}</span>", cells);
            Assert.Contains($"data-label=\"HPS\">{(row.Hps is { } hps ? Value(hps) : "—")}<", cells);
            Assert.Contains($"data-label=\"DTPS\">{(row.Dtps is { } dtps ? Value(dtps) : "—")}<", cells);
            Assert.Contains($"data-label=\"Iterations\">{Value(row.Iterations)}<", cells);
            Assert.Contains($"<pre>{WebUtility.HtmlEncode(row.Profile)}</pre>", table);
        }
        Assert.Equal(Report.Rows.Count, Regex.Matches(table, "<details>").Count);
    }

    [Fact]
    public void TitleAndHeadingNameTheSimResults()
    {
        Assert.Contains("<title>Sim results &#183; 0.5.1.0</title>", Html);
        Assert.Contains("<h1>Sim results</h1>", Html);
        Assert.Equal(["Damage per second", "Healing per second", "Damage taken per second", "Profiles"],
            Regex.Matches(Html, "<h2>(.*?)</h2>").Select(m => m.Groups[1].Value));
    }

    [Fact]
    public void APageOfOneDamageRowHasItsDpsBarAndItsTableRow()
    {
        var row = Report.Rows.First(r => r.Role == Role.Dps);

        var html = SimProfileReportFixture.Render(Report with { Rows = [row] });

        Assert.Equal(["Damage per second", "Profiles"], Regex.Matches(html, "<h2>(.*?)</h2>").Select(m => m.Groups[1].Value));
        Assert.Single(Regex.Matches(html, "<li class=\"bar\""));
        Assert.Contains("width:calc((100% - 4.5em) * 1)", html);
        Assert.Single(Regex.Matches(html, "<tr class=\"hero-row\""));
        Assert.Contains($"<pre>{WebUtility.HtmlEncode(row.Profile)}</pre>", html);
    }

    [Fact]
    public void RowsSharingAHeroHaveTheirProfileNameAndTheOtherRowsTheHeroAlone()
    {
        var first = Report.Rows.First(r => r.Role == Role.Tank);
        var second = first with { ProfileName = "hr_second", Dps = first.Dps + 1, Hps = first.Hps + 1, Dtps = first.Dtps + 1 };
        var html = SimProfileReportFixture.Render(Report with { Rows = [.. Report.Rows, second] });

        foreach (var id in new[] { "dps", "hps", "dtps" })
        {
            var section = Regex.Match(html, $"<section id=\"{id}\">(.*?)</section>", RegexOptions.Singleline).Groups[1].Value;
            Assert.Contains($"data-hero=\"{first.Hero}\" data-profile=\"{first.ProfileName}\"", section);
            Assert.Contains($"<span class=\"name\">{first.Hero}<small>{first.ProfileName}</small></span>", section);
            Assert.Contains($"<span class=\"name\">{first.Hero}<small>hr_second</small></span>", section);
        }
        Assert.Equal(Report.Rows.Count - 1, Regex.Matches(Regex.Match(html, "<section id=\"dps\">(.*?)</section>", RegexOptions.Singleline).Value, "<span class=\"name\">[^<]*</span>").Count);
        Assert.DoesNotContain("<small>", Html);
        var table = Regex.Match(html, "<section id=\"profiles\">(.*?)</section>", RegexOptions.Singleline).Groups[1].Value;
        Assert.True(table.IndexOf($"data-profile=\"{first.ProfileName}\"", StringComparison.Ordinal) < table.IndexOf("data-profile=\"hr_second\"", StringComparison.Ordinal));
        Assert.Contains($"<summary>Profile of {first.Hero} ({first.ProfileName})</summary>", table);
        Assert.Contains($"<summary>Profile of {first.Hero} (hr_second)</summary>", table);
        Assert.Equal(Report.Rows.Count + 1, Regex.Matches(table, "<details>").Count);
    }

    [Fact]
    public void HeadHasTheSettingsEveryRowShares()
    {
        var first = Report.Rows.First(r => r.Role == Role.Dps);
        var dummies = first.Profile[..first.Profile.IndexOf("dungeon=", StringComparison.Ordinal)] + "duration=90\ntargets=3\nseed=5\n"
            + first.Profile[first.Profile.IndexOf("actions", StringComparison.Ordinal)..];
        var second = first with { ProfileName = "hr_second", Profile = dummies, Iterations = 250 };

        string Head(params SimProfileReportRow[] rows) =>
            Regex.Match(SimProfileReportFixture.Render(Report with { Rows = rows }), "<header>(.*?)</header>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Equal(2, Regex.Matches(Head(first, first), "<p class=\"meta\">").Count);
        Assert.Contains("<span>3 training dummies</span><span>90 s</span><span>250 iterations</span><span>seed 5</span>", Head(second, second));
        var mixed = Head(first, second);
        Assert.Single(Regex.Matches(mixed, "<p class=\"meta\">"));
        Assert.DoesNotContain("iterations", mixed);
        Assert.DoesNotContain("seed", mixed);
        Assert.DoesNotContain("Default", mixed);
    }

    [Fact]
    public void NamesAndTextAreHtmlEncoded()
    {
        var aeona = Report.Rows[0];
        Assert.Equal("hr_aeona <test> & \"quotes\"", aeona.ProfileName);
        Assert.Contains("<td class=\"profile\" data-label=\"Profile\">hr_aeona &lt;test&gt; &amp; &quot;quotes&quot;</td>", Html);
        Assert.DoesNotContain("<test>", Html);
        Assert.DoesNotContain("\"quotes\"", Html);
        foreach (var row in Report.Rows)
        {
            Assert.Contains($"<span class=\"name\">{WebUtility.HtmlEncode(row.Hero)}</span>", Html);
            Assert.Contains(WebUtility.HtmlEncode(row.Profile), Html);
        }
        Assert.Contains("39,574", Html);
    }

    [Fact]
    public void HeadNamesPatchDungeonIterationsAndSeed()
    {
        var head = Regex.Match(Html, "<header>(.*?)</header>", RegexOptions.Singleline).Groups[1].Value;
        Assert.Contains("Patch 0.5.1.0", head);
        Assert.Contains("2026-12-07 12:00 UTC", head);
        Assert.Contains("<span>Default</span>", head);
        Assert.Contains("<span>Eternal 10</span>", head);
        Assert.Contains("1,000 iterations", head);
        Assert.Contains("seed 1", head);
    }

    [Fact]
    public void MarkupHasNoTitleAttributeAndNoComment()
    {
        var markup = Regex.Replace(Html, "<script.*?</script>", "", RegexOptions.Singleline);

        Assert.DoesNotMatch(new Regex(@"<[^>]*\stitle\s*=", RegexOptions.IgnoreCase), markup);
        Assert.DoesNotContain("<!--", markup);
    }

    private readonly record struct EmbeddedReport(string Fragment, JsonElement Data);

    private static List<EmbeddedReport> Reports(string html) =>
        [.. Regex.Matches(html, "<script type=\"application/json\" data-report=\"([^\"]*)\">(.*?)</script>", RegexOptions.Singleline)
            .Select(m => new EmbeddedReport(WebUtility.HtmlDecode(m.Groups[1].Value), JsonDocument.Parse(m.Groups[2].Value).RootElement))];

    [Fact]
    public void EachRowHasASimReportItsBarsAndItsHeroLinkTo()
    {
        var reports = Reports(Html);

        Assert.Equal(Report.Rows.Select(r => r.ProfileName), reports.Select(r => r.Fragment));
        foreach (var (row, (key, data)) in Report.Rows.Zip(reports))
        {
            Assert.Equal(row.Hero, data.GetProperty("hero").GetString());
            Assert.Equal(row.Profile, data.GetProperty("profile").GetString());
            Assert.Equal(row.Dps, data.GetProperty("result").GetProperty("meanDps").GetDouble(), row.Dps * 1e-6);
            var links = Regex.Matches(Html, $"<a href=\"#{Regex.Escape(Uri.EscapeDataString(key))}\"").Count;
            Assert.Equal(2 + (row.Hps != null ? 1 : 0) + (row.Dtps != null ? 1 : 0), links);
        }
    }

    [Fact]
    public void TwoRowsOfOneProfileNameHaveASimReportEach()
    {
        var row = Report.Rows.First(r => r.Role == Role.Dps);

        var html = SimProfileReportFixture.Render(Report with { Rows = [row, row with { Dps = row.Dps + 1 }] });

        Assert.Equal([row.ProfileName, row.ProfileName + "-2"], Reports(html).Select(r => r.Fragment));
        Assert.Contains($"<a href=\"#{row.ProfileName}-2\"", html);
    }

    [Fact]
    public void ADpsBarsTooltipHasTheSpreadOfTheFights()
    {
        var row = Report.Rows.First(r => r.Role == Role.Dps);
        string OneDecimal(double value) => value.ToString("N1", CultureInfo.InvariantCulture);

        var bar = Regex.Match(Section("dps"), $"<li class=\"bar\" data-hero=\"{row.Hero}\"[^>]*><a [^>]*data-tooltip=\"([^\"]*)\"").Groups[1].Value;

        Assert.Equal([row.ProfileName, $"Maximum: {OneDecimal(row.Dps + 100)}", $"Upper quartile: {OneDecimal(row.Dps + 50)}", $"Mean: {OneDecimal(row.Dps)}", $"Median: {OneDecimal(row.Dps + 1)}",
            $"Lower quartile: {OneDecimal(row.Dps - 50)}", $"Minimum: {OneDecimal(row.Dps - 100)}", $"Margin of error: {OneDecimal(row.DpsMargin)}"], WebUtility.HtmlDecode(bar).Split('\n'));
    }

    [Fact]
    public void ARowWithOverridesHasTheirCountBesideItsName()
    {
        var row = Report.Rows.First(r => r.Role == Role.Dps) with { ProfileName = "hr", Overrides = 2 };

        var html = SimProfileReportFixture.Render(Report with { Rows = [row, row with { ProfileName = "one", Overrides = 1 }] });

        Assert.Contains("data-label=\"Profile\">hr <span class=\"overrides\">2 overrides</span></td>", html);
        Assert.Contains("data-label=\"Profile\">one <span class=\"overrides\">1 override</span></td>", html);
        Assert.DoesNotContain("<span class=\"overrides\">", Html);
    }

    [Fact]
    public void APageNeedsAResultForEachRow()
    {
        Assert.Throws<ArgumentException>(() => SimProfileReportWriter.Render(Report, []));
    }

    [Fact]
    public void NumbersUseTheInvariantCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal(Html, SimProfileReportFixture.Render(Report));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
