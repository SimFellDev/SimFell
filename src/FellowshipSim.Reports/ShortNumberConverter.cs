using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.Reports;

public sealed class ShortNumberConverter : JsonConverter<double>
{
    public const string Format = "G7";

    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDouble();

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) =>
        writer.WriteRawValue(value.ToString(Format, CultureInfo.InvariantCulture));
}
