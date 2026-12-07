using System.Globalization;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.BulkSim;

public sealed record BulkSimProgress(string ProfileName, int Index, int Count)
{
    [JsonIgnore]
    public string Text => string.Format(CultureInfo.InvariantCulture, "{0} ({1} of {2})", ProfileName, Index + 1, Count);
}
