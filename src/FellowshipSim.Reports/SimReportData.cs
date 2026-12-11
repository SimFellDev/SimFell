using System.Text.Json;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

namespace FellowshipSim.Reports;

public sealed record SimReportData(
    string Title,
    string Hero,
    string Profile,
    SimResult Result,
    double Margin,
    double? MarginPercent,
    double ExternalMargin,
    double WindowSeconds,
    SimReportIcons Icons)
{
    public static SimReportData Of(string title, string hero, string profile, SimResult result) => new(title, hero, profile, result, result.Margin,
        double.IsFinite(result.MarginPercent) ? result.MarginPercent : null,
        DpsMoments.MarginOf(result.ExternalHealingRequiredStandardDeviation ?? 0, result.Iterations),
        SimTimeline.WindowSeconds, SimReportIcons.Of(result));

    public string ToJson() => JsonSerializer.Serialize(this, ReportJson.Options);
}
