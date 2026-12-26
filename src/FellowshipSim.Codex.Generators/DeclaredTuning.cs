using Microsoft.CodeAnalysis;

namespace FellowshipSim.Codex.Generators;

internal sealed record DeclaredTuning(bool IsHandWritten, bool IsInherited, string? Conflict, EquatableArray<string> Bases)
{
    public static DeclaredTuning Of(INamedTypeSymbol type)
    {
        var bases = new List<string>();
        for (var above = type.BaseType; above != null; above = above.BaseType) bases.Add(above.ToDisplayString());
        for (var owner = type; owner != null; owner = owner.BaseType)
        {
            var isOwn = SymbolEqualityComparer.Default.Equals(owner, type);
            if (owner.GetTypeMembers(TuningNames.TuningName).Length > 0) return new DeclaredTuning(isOwn, !isOwn, null, new([.. bases]));
            if (TuningNames.TunedNames.FirstOrDefault(name => owner.GetMembers(name).Length > 0) is { } conflict)
            {
                return new DeclaredTuning(false, false, conflict, new([.. bases]));
            }
        }
        return new DeclaredTuning(false, false, null, new([.. bases]));
    }

    public bool Hides(ICollection<string> recordClasses) => IsInherited || Bases.Any(recordClasses.Contains);
}
