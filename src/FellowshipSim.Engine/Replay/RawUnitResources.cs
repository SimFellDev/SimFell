using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal struct RawUnitResources
{
    public bool HasHitPoints;
    public double HitPoints;
    public bool HasMaxHitPoints;
    public double MaxHitPoints;
    public RawSlice MaxHitPointsText;
    public bool HasAbsorb;
    public double Absorb;
    public bool HasPosition;
    public double PositionX, PositionY;
    public RawSlice Resources;

    public static RawUnitResources Read(ref Utf8JsonReader reader, int offset)
    {
        var resources = default(RawUnitResources);
        bool hasX = false, hasY = false;
        if (reader.TokenType != JsonTokenType.StartObject) return resources;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("hitPoints"u8))
            {
                reader.Read();
                resources.HasHitPoints = reader.TokenType != JsonTokenType.Null;
                resources.HitPoints = RawEvent.Num(ref reader);
            }
            else if (reader.ValueTextEquals("maxHitPoints"u8))
            {
                reader.Read();
                resources.HasMaxHitPoints = reader.TokenType != JsonTokenType.Null;
                resources.MaxHitPoints = RawEvent.Num(ref reader);
                resources.MaxHitPointsText = RawSlice.Read(ref reader, offset);
            }
            else if (reader.ValueTextEquals("absorb"u8))
            {
                reader.Read();
                resources.HasAbsorb = reader.TokenType == JsonTokenType.Number;
                resources.Absorb = RawEvent.Num(ref reader);
            }
            else if (reader.ValueTextEquals("x"u8))
            {
                reader.Read();
                hasX = reader.TokenType == JsonTokenType.Number;
                resources.PositionX = RawEvent.Num(ref reader);
            }
            else if (reader.ValueTextEquals("y"u8))
            {
                reader.Read();
                hasY = reader.TokenType == JsonTokenType.Number;
                resources.PositionY = RawEvent.Num(ref reader);
            }
            else if (reader.ValueTextEquals("resources"u8))
            {
                reader.Read();
                resources.Resources = reader.TokenType == JsonTokenType.StartArray ? RawSlice.Read(ref reader, offset) : default;
            }
            else
            {
                reader.Read();
            }
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) reader.Skip();
        }
        resources.HasPosition = hasX && hasY;
        return resources;
    }
}
