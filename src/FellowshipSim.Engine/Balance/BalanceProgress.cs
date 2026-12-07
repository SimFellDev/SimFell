using System.Globalization;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Balance;

public sealed record BalanceProgress(string Hero, int Index, int Count)
{
    [JsonIgnore]
    public string Text => string.Format(CultureInfo.InvariantCulture, "{0} ({1} of {2})", Hero, Index + 1, Count);
}
