using System.Globalization;
using Microsoft.CodeAnalysis;

namespace FellowshipSim.Codex.Generators;

internal static class GearKinds
{
    private const string GearKindType = "FellowshipSim.Core.Import.GearKind";

    public static IncrementalValueProvider<EquatableArray<string>> Of(IncrementalValueProvider<Compilation> compilations) => compilations.Select((compilation, _) =>
        compilation.GetTypeByMetadataName(GearKindType) is { TypeKind: TypeKind.Enum } type
            ? new EquatableArray<string>([.. type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue)
                .OrderBy(f => Convert.ToInt64(f.ConstantValue, CultureInfo.InvariantCulture)).Select(f => f.Name)])
            : new EquatableArray<string>([]));

    public static string? OfSlot(IReadOnlyList<string> kinds, string slot) => kinds.Contains(slot) ? slot : kinds.FirstOrDefault(k => k + "s" == slot);
}
