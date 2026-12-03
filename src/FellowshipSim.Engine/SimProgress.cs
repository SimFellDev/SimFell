using System.Globalization;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine;

public sealed record SimProgress(int CompletedFights, int Fights, double? Error = null, double? TargetError = null)
{
    [JsonIgnore]
    public double Fraction
    {
        get
        {
            double fights = Fights == 0 ? 1 : (double)CompletedFights / Fights;
            return TargetError is > 0 and var target && Error is > 0 and var error && double.IsFinite(error)
                ? Math.Max(fights, Math.Min(1, target * target / (error * error)))
                : fights;
        }
    }

    [JsonIgnore]
    public string Text => TargetError is > 0 and var target
        ? string.Format(CultureInfo.InvariantCulture, "{0:N0} fights, error {1}, target {2:0.###}%", CompletedFights,
            Error is { } error && double.IsFinite(error) ? error.ToString("0.###", CultureInfo.InvariantCulture) + "%" : "–", target)
        : string.Format(CultureInfo.InvariantCulture, "{0:N0} of {1:N0} fights", CompletedFights, Fights);
}
