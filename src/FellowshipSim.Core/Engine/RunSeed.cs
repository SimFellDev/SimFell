using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json.Serialization;

namespace FellowshipSim.Core.Engine;

[JsonConverter(typeof(RunSeedConverter))]
public readonly record struct RunSeed
{
    private const int UuidBytes = 16;

    private readonly Guid _uuid;

    private readonly int? _number;

    private RunSeed(Guid uuid, int? number) => (_uuid, _number) = (uuid, number);

    public static RunSeed New() => new(Guid.NewGuid(), null);

    public static implicit operator RunSeed(int number) => new(Guid.Empty, number);

    public static RunSeed? Parse(string text) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number
        : Guid.TryParseExact(text, UuidFormat, out var uuid) ? new RunSeed(uuid, null)
        : null;

    private const string UuidFormat = "D";

    public override string ToString() => _number?.ToString(CultureInfo.InvariantCulture) ?? _uuid.ToString(UuidFormat);

    internal FightSeed Key
    {
        get
        {
            if (_number is { } number) return new FightSeed(0, unchecked((uint)number));
            Span<byte> bytes = stackalloc byte[UuidBytes];
            _uuid.TryWriteBytes(bytes, bigEndian: true, out _);
            return new FightSeed(BinaryPrimitives.ReadUInt64BigEndian(bytes), BinaryPrimitives.ReadUInt64BigEndian(bytes[sizeof(ulong)..]));
        }
    }
}
