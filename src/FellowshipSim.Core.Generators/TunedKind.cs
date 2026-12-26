using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FellowshipSim.Core.Generators;

internal sealed class TunedKind
{
    private const string NameProperty = "Name";

    public static readonly TunedKind Ability = new("Ability", "FellowshipSim.Core.Domain.Ability", "Ability",
        ["Abilities", "WeaponAbilities", "CommonAbilities"], ["AbilityName", "EffectName"]);

    private static readonly TunedKind Hero = new("Hero", "FellowshipSim.Core.Domain.Hero", "Hero", [], ["HeroName"]);

    private static readonly TunedKind[] All =
    [
        Ability,
        Hero,
        new("Talent", "FellowshipSim.Core.Domain.Talent", "Talent", ["Talents"], ["TalentName"]),
        new("Aspect", "FellowshipSim.Core.Customization.Aspects.Aspect", "Aspect", ["Aspects"], ["AspectName"]),
        new("Sigil", "FellowshipSim.Core.Customization.Sigils.Sigil", "Sigil", ["Sigils"], ["SigilName"]),
        new("ProtectiveEnchant", "FellowshipSim.Core.Customization.ProtectiveEnchants.ProtectiveEnchant", "ProtectiveEnchant",
            ["ProtectiveEnchants"], ["ProtectiveEnchantName"]),
        new("Glyph", "FellowshipSim.Core.Customization.Glyphs.Glyph", "Glyph", ["Glyphs"], ["GlyphName"]),
        new("Relic", "FellowshipSim.Core.Customization.RelicPassives.RelicPassive", "RelicPassive", ["RelicPassives"], ["RelicPassiveName"]),
        new("Weapon", "FellowshipSim.Core.Customization.Weapons.Weapon", "Weapon", ["Weapons"], ["WeaponPowerName"]),
        new("Legendary", "FellowshipSim.Core.Customization.Legendaries.Legendary", "Legendary", ["Legendaries"], []),
    ];

    private readonly string _baseType;

    private readonly string[] _folders;

    private readonly string[] _nameConstants;

    private TunedKind(string member, string baseType, string prefix, string[] folders, string[] nameConstants)
    {
        Member = member;
        Prefix = prefix;
        _baseType = baseType;
        _folders = folders;
        _nameConstants = nameConstants;
    }

    public string Member { get; }

    public string Prefix { get; }

    public static bool HasGameRecords(string namespaceName) => TuningNames.IsIn(namespaceName, TuningNames.HeroesNamespace)
        || All.Any(kind => kind._folders.Any(folder => namespaceName == TuningNames.CustomizationNamespace + "." + folder));

    public static TunedKind? Of(INamedTypeSymbol record)
    {
        for (var outer = record; outer != null; outer = outer.ContainingType)
        {
            for (var type = outer; type != null; type = type.BaseType)
            {
                var name = type.ToDisplayString();
                if (All.FirstOrDefault(kind => kind._baseType == name) is { } found) return found;
            }
        }
        var folder = record.ContainingNamespace.Name;
        return All.FirstOrDefault(kind => kind._folders.Contains(folder))
            ?? (TuningNames.IsIn(record.ContainingNamespace.ToDisplayString(), TuningNames.HeroesNamespace) ? Hero : null);
    }

    public string? RecordName(INamedTypeSymbol record)
    {
        foreach (var constant in _nameConstants)
        {
            if (Members(record, constant).OfType<IFieldSymbol>().FirstOrDefault(field => field.IsConst)?.ConstantValue is string name) return name;
        }
        return Members(record, NameProperty).OfType<IPropertySymbol>().SelectMany(property => property.DeclaringSyntaxReferences)
            .Select(reference => reference.GetSyntax()).OfType<PropertyDeclarationSyntax>()
            .Select(property => (property.ExpressionBody?.Expression as LiteralExpressionSyntax)?.Token.Value as string)
            .FirstOrDefault(name => name != null);
    }

    private static IEnumerable<ISymbol> Members(INamedTypeSymbol record, string name)
    {
        for (var type = record; type != null; type = type.BaseType)
        {
            foreach (var member in type.GetMembers(name)) yield return member;
        }
    }
}
