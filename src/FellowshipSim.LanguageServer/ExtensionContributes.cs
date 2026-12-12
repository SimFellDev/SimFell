using FellowshipSim.Engine.Simc;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FellowshipSim.Core.APL;

namespace FellowshipSim.LanguageServer;

public static partial class ExtensionContributes
{
    public const string Language = "simc";
    private const string AppCssFile = "app.css";
    private const string DesignSystemCssFile = "design-system.css";

    private const string ContributesProperty = "contributes";
    private const string SemanticTokenTypesProperty = "semanticTokenTypes";
    private const string ConfigurationDefaultsProperty = "configurationDefaults";
    private const string TokenColorCustomizationsProperty = "editor.semanticTokenColorCustomizations";
    private const string RulesProperty = "rules";
    private const string IdProperty = "id";
    private const string DescriptionProperty = "description";
    private const string ForegroundProperty = "foreground";
    private const string ItalicProperty = "italic";
    private const string UnderlineProperty = "underline";
    private const string ColorDeclaration = "color";
    private const string FontStyleDeclaration = "font-style";
    private const string TextDecorationDeclaration = "text-decoration";
    private const string ItalicValue = "italic";
    private const string UnderlineValue = "underline";
    private const int ValueGroup = 2;
    private const int JsonIndentSize = 2;

    public readonly record struct Contribution(JsonArray Types, JsonObject Rules);

    [GeneratedRegex(@"\.tok-([a-z]+)\s*\{([^}]*)\}")]
    private static partial Regex TokenRule();

    [GeneratedRegex(@"([a-z-]+)\s*:\s*([^;]+);")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"(--[a-z0-9-]+)\s*:\s*([^;]+);")]
    private static partial Regex CustomProperty();

    [GeneratedRegex(@"^var\((--[a-z0-9-]+)\)$")]
    private static partial Regex Var();

    public static void Write(string packageJson, string cssFolder)
    {
        var package = JsonNode.Parse(File.ReadAllText(packageJson))!.AsObject();
        Apply(package, cssFolder);
        File.WriteAllText(packageJson, package.ToJsonString(new JsonSerializerOptions { WriteIndented = true, IndentSize = JsonIndentSize }) + "\n");
    }

    public static void Apply(JsonObject package, string cssFolder)
    {
        var (types, rules) = Of(cssFolder);
        var contributes = package[ContributesProperty]!.AsObject();
        contributes[SemanticTokenTypesProperty] = types;
        var defaults = contributes[ConfigurationDefaultsProperty] as JsonObject ?? [];
        defaults[TokenColorCustomizationsProperty] = new JsonObject { [RulesProperty] = rules };
        contributes[ConfigurationDefaultsProperty] = defaults;
    }

    public static Contribution Of(string cssFolder)
    {
        var appCss = File.ReadAllText(Path.Combine(cssFolder, AppCssFile));
        var designSystem = File.ReadAllText(Path.Combine(cssFolder, DesignSystemCssFile));
        var properties = CustomProperty().Matches(appCss).ToDictionary(m => m.Groups[1].Value, m => m.Groups[ValueGroup].Value.Trim());
        var classes = TokenRule().Matches(designSystem).ToDictionary(m => m.Groups[1].Value, m => m.Groups[ValueGroup].Value);

        var types = new JsonArray();
        var rules = new JsonObject();
        foreach (var kind in Enum.GetValues<AplTokenKind>())
        {
            var type = SemanticTokenTypes.Of(kind);
            types.Add(new JsonObject { [IdProperty] = type, [DescriptionProperty] = $"An action list's {kind.ToString().ToLowerInvariant()} token." });
            if (!classes.TryGetValue(kind.ToString().ToLowerInvariant(), out var body)) continue;

            var style = new JsonObject();
            foreach (Match declaration in Declaration().Matches(body))
            {
                var value = declaration.Groups[ValueGroup].Value.Trim();
                switch (declaration.Groups[1].Value)
                {
                    case ColorDeclaration: style[ForegroundProperty] = Resolve(value, properties); break;
                    case FontStyleDeclaration when value == ItalicValue: style[ItalicProperty] = true; break;
                    case TextDecorationDeclaration when value.StartsWith(UnderlineValue, StringComparison.Ordinal): style[UnderlineProperty] = true; break;
                }
            }
            if (style.Count > 0) rules[$"{type}:{Language}"] = style;
        }
        return new Contribution(types, rules);
    }

    private static string Resolve(string value, Dictionary<string, string> properties)
    {
        while (Var().Match(value) is { Success: true } var)
        {
            value = properties.TryGetValue(var.Groups[1].Value, out var next)
                ? next
                : throw new InvalidOperationException($"app.css has no {var.Groups[1].Value}.");
        }
        return value;
    }
}
