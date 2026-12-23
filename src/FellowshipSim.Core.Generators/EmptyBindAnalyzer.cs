using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace FellowshipSim.Core.Generators;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyBindAnalyzer : DiagnosticAnalyzer
{
    public const string BindName = "Bind";

    public const string EmptyBindId = "SIMFELL001";

    public const string InheritedEmptyBindId = "SIMFELL002";

    private const string Category = "Content";

    private const string DiscardName = "_";

    public static readonly DiagnosticDescriptor EmptyBind = new(
        EmptyBindId, "A Bind hook has an empty body",
        "{0}.Bind is empty, so the class does nothing in a sim; bind its mechanic, or disable " + EmptyBindId
        + " with #pragma and give the reason in the hero's NOTES.md or the commit message",
        Category, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor InheritedEmptyBind = new(
        InheritedEmptyBindId, "A class has the empty Bind of a base class",
        "{0} declares no Bind and has the empty Bind of {1}, so the class does nothing in a sim; bind its mechanic, or "
        + "disable " + InheritedEmptyBindId + " with #pragma and give the reason in the hero's NOTES.md or the commit message",
        Category, DiagnosticSeverity.Error, true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(EmptyBind, InheritedEmptyBind);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!IsBindHook(method) || method.IsAbstract) return;
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(context.CancellationToken) is not MethodDeclarationSyntax declaration || !IsEmpty(declaration)) continue;
            context.ReportDiagnostic(Diagnostic.Create(EmptyBind, declaration.Identifier.GetLocation(), method.ContainingType.Name));
        }
    }

    private static void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsStatic) return;
        if (type.GetMembers(BindName).OfType<IMethodSymbol>().Any(IsBindHook)) return;
        var inherited = InheritedBind(type);
        if (inherited == null || inherited.IsAbstract || inherited.IsSealed) return;
        if (!inherited.DeclaringSyntaxReferences.Any(r => r.GetSyntax(context.CancellationToken) is MethodDeclarationSyntax declaration && IsEmpty(declaration))) return;
        foreach (var location in type.Locations.Where(l => l.IsInSource))
        {
            context.ReportDiagnostic(Diagnostic.Create(InheritedEmptyBind, location, type.Name, inherited.ContainingType.Name));
        }
    }

    private static IMethodSymbol? InheritedBind(INamedTypeSymbol type)
    {
        for (var baseType = type.BaseType; baseType != null; baseType = baseType.BaseType)
        {
            var hook = baseType.GetMembers(BindName).OfType<IMethodSymbol>().FirstOrDefault(IsBindHook);
            if (hook != null) return hook;
        }
        return null;
    }

    private static bool IsBindHook(IMethodSymbol method) =>
        method.Name == BindName && method.MethodKind == MethodKind.Ordinary && !method.IsStatic
        && (method.IsOverride || method.IsVirtual || method.IsAbstract || ImplementsInterfaceBind(method));

    private static bool ImplementsInterfaceBind(IMethodSymbol method) =>
        method.ContainingType.AllInterfaces
            .SelectMany(i => i.GetMembers(BindName).OfType<IMethodSymbol>())
            .Any(member => SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(member), method));

    private static bool IsEmpty(MethodDeclarationSyntax declaration)
    {
        if (declaration.Body is { } body)
        {
            return body.Statements.All(s => s is EmptyStatementSyntax or ReturnStatementSyntax { Expression: null });
        }
        return declaration.ExpressionBody is { Expression: AssignmentExpressionSyntax assignment }
            && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
            && assignment.Left is IdentifierNameSyntax { Identifier.ValueText: DiscardName }
            && assignment.Right is IdentifierNameSyntax or LiteralExpressionSyntax;
    }
}
