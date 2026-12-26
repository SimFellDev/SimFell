using System;

namespace FellowshipSim.Core.Generators;

internal sealed class TunedRow(string record, string slug, string property, string code) : IEquatable<TunedRow>
{
    public string Record { get; } = record;

    public string Slug { get; } = slug;

    public string Property { get; } = property;

    public string Code { get; } = code;

    public bool Equals(TunedRow? other) => other != null && Record == other.Record && Property == other.Property && Code == other.Code;

    public override bool Equals(object? obj) => Equals(obj as TunedRow);

    public override int GetHashCode() => Code.GetHashCode();
}
