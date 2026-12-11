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
    SimReportIcons Icons);
