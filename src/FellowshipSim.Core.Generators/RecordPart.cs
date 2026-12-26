using System;

namespace FellowshipSim.Core.Generators;

internal sealed class RecordPart(string namespaceName, string typePath, bool hasTuning, string constants, string properties) : IEquatable<RecordPart>
{
    public const char Separator = ',';

    public string Namespace { get; } = namespaceName;

    public string TypePath { get; } = typePath;

    public bool HasTuning { get; } = hasTuning;

    public string Constants { get; } = constants;

    public string Properties { get; } = properties;

    public bool Equals(RecordPart? other) => other != null && Namespace == other.Namespace && TypePath == other.TypePath && HasTuning == other.HasTuning
        && Constants == other.Constants && Properties == other.Properties;

    public override bool Equals(object? obj) => Equals(obj as RecordPart);

    public override int GetHashCode() => TypePath.GetHashCode();
}
