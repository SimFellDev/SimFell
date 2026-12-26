using System;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace FellowshipSim.Core.Generators;

internal static class TuningNames
{
    public const string Tuning = "Tuning";

    public const string Tuned = "Tuned";

    public const string HeroesNamespace = "FellowshipSim.Core.Heroes";

    public const string CustomizationNamespace = "FellowshipSim.Core.Customization";

    private const string Constants = "Constants";

    private const string RecordTuningType = "FellowshipSim.Core.Overrides.RecordTuning";

    private const string DamageMultiplier = "DamageMultiplier";

    private const string ConstantSlugEnd = "_constant";

    private const string ByRankNameEnd = "ByRank";

    private static readonly string[] IdNameEnds = ["Id", "Ids"];

    private static readonly string[] AbilityFieldConstants = ["Coefficient", "CastTime", "CastTimeSeconds", "Cooldown", "CooldownSeconds", "Charges"];

    public static bool IsIn(string namespaceName, string outer) =>
        namespaceName == outer || namespaceName.StartsWith(outer + ".", StringComparison.Ordinal);

    public static bool IsValueName(string name) => !IdNameEnds.Any(end => name.EndsWith(end, StringComparison.Ordinal));

    public static bool IsNumber(ITypeSymbol type) => type.SpecialType is SpecialType.System_Int32 or SpecialType.System_Double;

    public static bool IsTuning(ITypeSymbol? type) =>
        type is { Name: Tuning, ContainingType: not null } && type.BaseType?.ToDisplayString() == RecordTuningType;

    public static bool IsAbilityFieldConstant(TunedKind kind, string property) =>
        kind == TunedKind.Ability && AbilityFieldConstants.Contains(property);

    public static INamedTypeSymbol RecordOf(IFieldSymbol field) =>
        field.ContainingType is { Name: Constants, ContainingType: { } record } ? record : field.ContainingType;

    public static IFieldSymbol? ValueConstant(INamedTypeSymbol record, string name) =>
        IsValueName(name) ? record.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault(field => field.IsConst && IsNumber(field.Type)) : null;

    public static string? SlugOf(TunedKind kind, INamedTypeSymbol record, string property, bool isByRank)
    {
        if (IsAbilityFieldConstant(kind, property)) return null;
        var isRecordField = property.Length > kind.Prefix.Length && property.StartsWith(kind.Prefix, StringComparison.Ordinal)
            && ValueConstant(record, property) != null;
        var name = isRecordField ? property.Substring(kind.Prefix.Length) : property;
        if (isByRank && name.EndsWith(ByRankNameEnd, StringComparison.Ordinal)) name = name.Substring(0, name.Length - ByRankNameEnd.Length);
        var isTaken = !isRecordField && ValueConstant(record, kind.Prefix + name) != null || kind == TunedKind.Ability && name == DamageMultiplier;
        return Snake(name) + (isTaken ? ConstantSlugEnd : "");
    }

    private static string Snake(string name)
    {
        var slug = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var startsWord = i > 0 && char.IsUpper(name[i]) && (!char.IsUpper(name[i - 1]) || i + 1 < name.Length && char.IsLower(name[i + 1]));
            if (startsWord) slug.Append('_');
            slug.Append(char.ToLowerInvariant(name[i]));
        }
        return slug.ToString();
    }
}
