using System.Text;
using System.Text.Json.Serialization;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.Customization.Weapons;
using FellowshipSim.Core.Import;
using Superpower;
using Superpower.Model;

namespace FellowshipSim.Core.APL;

public sealed record AplName(string Slug, string Name, string? Description = null);

public sealed record AplTargetSelectionName(AplTargetSelection Selection, string Prefix, string Label);

[JsonConverter(typeof(JsonStringEnumConverter<AplTokenKind>))]
public enum AplTokenKind
{
    Number,
    Operator,
    Parenthesis,
    Named,
    Resource,
    Buff,
    Debuff,
    Cooldown,
    Function,
    Unknown,
    Comment,
    List,
    Keyword,
}

public sealed record AplTokenSpan(int Start, int Length, AplTokenKind Kind, string? Problem = null);

public sealed record AplExpressionCheck(
    IReadOnlyList<AplTokenSpan> Tokens, string? Error, int? ErrorStart, string? InWords = null,
    IReadOnlyList<AplConditionItem>? Condition = null);

public sealed class AplVocabulary
{
    private const int AggregatePrefixOffset = 2;

    private readonly Hero? _hero;

    public string Hero { get; }
    public IReadOnlyList<AplName> Abilities { get; }
    public IReadOnlyList<AplName> Resources { get; }
    public IReadOnlyList<AplName> Auras { get; }
    public IReadOnlyCollection<string> Named => PropertyExpression.Named.Keys.ToList();
    public IReadOnlyList<string> NumberedExamples => PropertyExpression.Numbered.Select(n => n.ExamplePath).ToList();
    public IReadOnlyCollection<string> MemberValues => PropertyExpression.MemberValues.Keys.ToList();
    public IReadOnlyList<string> MemberAuraProperties => PropertyExpression.MemberAuraProperties;
    public IReadOnlyDictionary<string, AbilityTargetKind> MemberTargets { get; }
    public IReadOnlyList<string> AllyTargets { get; }
    public IReadOnlyDictionary<string, IReadOnlyCollection<string>> Scopes => PropertyExpression.Scopes;
    public IReadOnlyList<AplName> Channels { get; }
    public IReadOnlyList<string> TickingChannels { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<AplName>> ScopeNames => new Dictionary<string, IReadOnlyList<AplName>>
    {
        [PropertyExpression.BuffScope] = Auras,
        [PropertyExpression.DebuffScope] = Auras,
        [PropertyExpression.DotScope] = Auras,
        [PropertyExpression.CooldownScope] = Abilities,
        [PropertyExpression.ActionScope] = Abilities,
        [PropertyExpression.ChannelScope] = Channels,
    };
    public IReadOnlyDictionary<string, IReadOnlyList<AplName>> BuildNames { get; }
    public IReadOnlyCollection<string> ActionValues => PropertyExpression.ActionValues.Keys.ToList();
    public string ResourcePrefix => PropertyExpression.ResourcePrefix;
    public string DeficitSuffix => PropertyExpression.DeficitSuffix;
    public IReadOnlyList<AplTargetSelectionName> TargetSelections { get; } = Enum.GetValues<AplTargetSelection>()
        .Select(s => new AplTargetSelectionName(s, AplTargetIf.Prefix(s), AplTargetIf.Label(s))).ToList();
    public IReadOnlyList<string> ListActions { get; } = Enum.GetValues<AplListAction>().Select(a => a.Name()).ToList();
    public string DefaultList => AplActionLine.DefaultList;
    public IReadOnlyList<string> RepeatableAbilities { get; }

    [JsonConstructor]
    public AplVocabulary(string hero, IReadOnlyList<AplName> abilities, IReadOnlyList<AplName> resources, IReadOnlyList<AplName> auras,
        IReadOnlyList<string> repeatableAbilities, IReadOnlyDictionary<string, IReadOnlyList<AplName>> buildNames,
        IReadOnlyList<AplName> channels, IReadOnlyList<string> tickingChannels, IReadOnlyDictionary<string, AbilityTargetKind>? memberTargets = null,
        IReadOnlyList<string>? allyTargets = null)
    {
        Hero = hero;
        MemberTargets = memberTargets ?? new Dictionary<string, AbilityTargetKind>();
        AllyTargets = allyTargets ?? [];
        Abilities = abilities;
        Channels = channels;
        TickingChannels = tickingChannels;
        Resources = resources;
        Auras = auras;
        RepeatableAbilities = repeatableAbilities;
        BuildNames = buildNames;
    }

    private AplVocabulary(string heroName, Hero hero, IReadOnlyList<Weapon> weapons, IEnumerable<AuraDef> gearAuras)
    {
        _hero = hero;
        Hero = heroName;
        Abilities = hero.Abilities.Select(a => new AplName(AplNames.Slug(a.Name), a.Name)).DistinctBy(n => n.Slug).ToList();
        Channels = hero.Abilities.Where(a => a.IsChanneled).Select(a => new AplName(AplNames.Slug(a.Name), a.Name)).DistinctBy(n => n.Slug).ToList();
        TickingChannels = hero.Abilities.Where(a => a.HasChannelTicks).Select(a => AplNames.Slug(a.Name)).Distinct().ToList();
        MemberTargets = hero.Abilities.Where(AplAction.TargetsMember).DistinctBy(a => AplNames.Slug(a.Name))
            .ToDictionary(a => AplNames.Slug(a.Name), a => a.TargetKind);
        AllyTargets = hero.Abilities.Where(AplAction.TargetsAlly).Select(a => AplNames.Slug(a.Name)).Distinct().ToList();
        RepeatableAbilities = hero.Abilities
            .Where(a => a.Category != AbilityCategory.None && a.Cooldown == SimTime.Zero
                        && a.GetType().GetMethod(nameof(Ability.CanCast), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                            [typeof(SimulationContext), typeof(bool), typeof(CastRefusal).MakeByRefType()])!.DeclaringType == typeof(Ability))
            .Select(a => AplNames.Slug(a.Name)).Distinct().ToList();
        Resources = hero.ResourceDefs.Append(Domain.Hero.SpiritPoints)
            .SelectMany(r => r.Aliases.Prepend(r.AplName).Select(slug => new AplName(slug, r.Name)))
            .DistinctBy(n => n.Slug).ToList();
        var owners = new[] { hero.GetType() }
            .Concat(hero.Abilities.Select(a => a.GetType()))
            .Concat(hero.Talents.Select(t => t.GetType()))
            .Concat(Catalog.GearTypes(heroName));
        Auras = AuraDef.DeclaredOn(owners).Concat(hero.RuntimeAuras).Concat(gearAuras).Select(a => a.Name)
            .Concat(hero is ITargetEffects effects ? effects.TargetEffectNames : [])
            .Select(name => new AplName(AplNames.Slug(name), name))
            .DistinctBy(n => n.Slug).OrderBy(n => n.Slug, StringComparer.Ordinal).ToList();
        BuildNames = PropertyExpression.BuildScopes.Keys.ToDictionary(scope => scope, scope => Names(scope switch
        {
            PropertyExpression.TalentScope => hero.Talents.Select(t => t.Name),
            PropertyExpression.BlessingScope => Catalog.AllGlyphs.Select(b => b.Name),
            PropertyExpression.LegendaryScope => Catalog.Legendaries(heroName).Select(l => l.Name),
            PropertyExpression.WeaponTraitScope => Catalog.AllAugmentations.Select(t => t.Name),
            PropertyExpression.WeaponScope => weapons.SelectMany(w => w.Ability is { } ability ? [w.Name, ability.Name] : new[] { w.Name }),
            _ => throw new InvalidOperationException($"No names for the build scope `{scope}`."),
        }));
    }

    private static IReadOnlyList<AplName> Names(IEnumerable<string> names) =>
        names.Select(name => new AplName(AplNames.Slug(name), name)).DistinctBy(n => n.Slug).OrderBy(n => n.Slug, StringComparer.Ordinal).ToList();

    public static AplVocabulary For(string heroName)
    {
        var tree = Catalog.CreateHero(heroName).TalentTreeSlots;
        var hero = HeroImporter.Import(new CharacterBuild { Hero = heroName, Talents = tree.Select(s => s.TalentId).ToList() });
        var weapons = Catalog.AllWeapons.ToList();
        foreach (var weapon in weapons) weapon.Equip(hero);
        var gear = HeroImporter.Import(new CharacterBuild { Hero = heroName });
        foreach (var glyph in Catalog.AllGlyphs) glyph.Bind(gear);
        foreach (var augmentation in Catalog.AllAugmentations) augmentation.Bind(gear);
        foreach (var relic in Catalog.AllRelicPassives) relic.Bind(gear);
        foreach (var legendary in Catalog.Legendaries(heroName)) legendary.Bind(gear);
        return new AplVocabulary(Catalog.Heroes.Keys.First(k => k.Equals(heroName, StringComparison.OrdinalIgnoreCase)), hero, weapons, gear.RuntimeAuras);
    }

    private AplTokenClassification ClassifyAggregated(PropertyExpression property) =>
        property.IsEnemyAggregate
            ? Classify(property)
            : new AplTokenClassification(AplTokenKind.Unknown, $"`{property.Aggregate!.Value.Prefix()}:` reads `{PropertyExpression.DotScope}.<name>.{AplEnemyAggregates.Property}` or `{PropertyExpression.DebuffScope}.<name>.{AplEnemyAggregates.Property}`; it reads as 0 here.");

    public AplTokenClassification Classify(PropertyExpression property)
    {
        if (PropertyExpression.Named.ContainsKey(property.PropertyPath)) return new AplTokenClassification(AplTokenKind.Named, null);
        if (PropertyExpression.NumberedOf(property.PropertyPath) != null) return new AplTokenClassification(AplTokenKind.Named, null);
        if (property.Scope == PropertyExpression.MemberScope)
        {
            return PropertyExpression.MemberValues.ContainsKey(property.Property!)
                ? new AplTokenClassification(AplTokenKind.Named, null)
                : new AplTokenClassification(AplTokenKind.Unknown, $"`{PropertyExpression.MemberScope}` has no value `{property.Property}` (it has {string.Join(", ", PropertyExpression.MemberValues.Keys)}, and {PropertyExpression.MemberBuffScope}.<aura>.<property>).");
        }
        if (property.Scope == PropertyExpression.MemberBuffScope)
        {
            if (!PropertyExpression.MemberAuraProperties.Contains(property.Property!))
            {
                return new AplTokenClassification(AplTokenKind.Unknown, $"`{PropertyExpression.MemberBuffScope}` has no property `{property.Property}` (it has {string.Join(", ", PropertyExpression.MemberAuraProperties)}).");
            }
            return Auras.Any(a => a.Slug == property.Name) ? new AplTokenClassification(AplTokenKind.Buff, null) : new AplTokenClassification(AplTokenKind.Unknown, $"{Hero} has no aura named `{property.Name}`.");
        }
        if (Resources.Any(r => r.Slug == property.ResourceName)) return new AplTokenClassification(AplTokenKind.Resource, null);
        if (property.Scope != null && (PropertyExpression.BuildScopes.ContainsKey(property.Scope) || property.Scope == PropertyExpression.VariableScope))
        {
            return new AplTokenClassification(AplTokenKind.Named, null);
        }
        if (property.Scope is PropertyExpression.PrevScope or PropertyExpression.PrevGcdScope)
        {
            var hero = _hero ?? throw new InvalidOperationException($"This vocabulary of {Hero} was read from JSON and has no hero to check against.");
            return AplNames.FindAbility(hero, property.Name!) != null
                ? new AplTokenClassification(AplTokenKind.Cooldown, null)
                : new AplTokenClassification(AplTokenKind.Unknown, $"{Hero} has no ability named `{property.Name}`.");
        }
        if (property.Scope == PropertyExpression.ActiveDotScope)
        {
            return Auras.Any(a => a.Slug == property.Name) ? new AplTokenClassification(AplTokenKind.Debuff, null) : new AplTokenClassification(AplTokenKind.Unknown, $"{Hero} has no debuff named `{property.Name}`.");
        }
        if (property.Scope == null && PropertyExpression.OfAction(property.PropertyPath, "") != null) return new AplTokenClassification(AplTokenKind.Named, null);
        if (property.Scope == null) return new AplTokenClassification(AplTokenKind.Unknown, $"{Hero} has no value or resource named `{property.PropertyPath}`; it reads as 0.");

        var properties = PropertyExpression.Scopes[property.Scope];
        if (!properties.Contains(property.Property))
        {
            return new AplTokenClassification(AplTokenKind.Unknown, $"`{property.Scope}` has no property `{property.Property}` (it has {string.Join(", ", properties)}).");
        }
        if (property.Scope is PropertyExpression.CooldownScope or PropertyExpression.ActionScope)
        {
            var hero = _hero ?? throw new InvalidOperationException($"This vocabulary of {Hero} was read from JSON and has no hero to check against.");
            return AplNames.FindAbility(hero, property.Name!) != null
                ? new AplTokenClassification(AplTokenKind.Cooldown, null)
                : new AplTokenClassification(AplTokenKind.Unknown, $"{Hero} has no ability named `{property.Name}`.");
        }
        if (property.Scope == PropertyExpression.ChannelScope) return ClassifyChannel(property.Name!, property.Property!);
        if (Auras.All(a => a.Slug != property.Name)) return new AplTokenClassification(AplTokenKind.Unknown, $"{Hero} has no aura named `{property.Name}`.");
        return property.Scope == PropertyExpression.BuffScope ? new AplTokenClassification(AplTokenKind.Buff, null) : new AplTokenClassification(AplTokenKind.Debuff, null);
    }

    internal AplTokenClassification ClassifyChannel(string ability, string property)
    {
        if (Channels.All(c => c.Slug != ability))
        {
            return new AplTokenClassification(AplTokenKind.Unknown, Abilities.Any(a => a.Slug == ability)
                ? $"`{ability}` is not a channel; `{property}` reads as 0."
                : $"{Hero} has no ability named `{ability}`.");
        }
        if (property == PropertyExpression.ChannelTicksProperty && !TickingChannels.Contains(ability))
        {
            return new AplTokenClassification(AplTokenKind.Unknown, $"The channel of `{ability}` has no ticks; `{property}` reads as 0.");
        }
        return new AplTokenClassification(AplTokenKind.Cooldown, null);
    }

    public AplExpressionCheck CheckList(string text) => AplListCheck.Check(this, text);

    public AplExpressionCheck Check(string text)
    {
        var tokenized = AplParser.Tokenize(text);
        if (!tokenized.HasValue)
        {
            return new AplExpressionCheck([], tokenized.FormatErrorMessageFragment(), tokenized.ErrorPosition.Absolute);
        }

        var tokens = Classified(tokenized.Value.ToArray());
        var inWords = InWords(text, tokenized.Value);

        try
        {
            var expression = AplParser.ParseExpression(text);
            return new AplExpressionCheck(tokens, null, null, inWords, AplCondition.Rows(expression));
        }
        catch (ParseException exception)
        {
            return new AplExpressionCheck(tokens, exception.Message, exception.ErrorPosition.HasValue ? exception.ErrorPosition.Absolute : text.Length, inWords);
        }
    }

    internal List<AplTokenSpan> Classified(Token<AplToken>[] all) => all.Select((t, i) =>
    {
        var (kind, problem) = t.Kind switch
        {
            AplToken.Number => new AplTokenClassification(AplTokenKind.Number, null),
            AplToken.LParen or AplToken.RParen => new AplTokenClassification(AplTokenKind.Parenthesis, null),
            AplToken.Identifier when i + 1 < all.Length && all[i + 1].Kind == AplToken.LParen
                                     && AplFunctions.ByName.ContainsKey(t.ToStringValue()) => new AplTokenClassification(AplTokenKind.Function, null),
            AplToken.Identifier when i + 1 < all.Length && all[i + 1].Kind == AplToken.Colon
                                     && AplEnemyAggregates.ByPrefix.ContainsKey(t.ToStringValue()) => new AplTokenClassification(AplTokenKind.Keyword, null),
            AplToken.Identifier when i >= AggregatePrefixOffset && all[i - 1].Kind == AplToken.Colon && all[i - AggregatePrefixOffset].Kind == AplToken.Identifier
                                     && AplEnemyAggregates.ByPrefix.ContainsKey(all[i - AggregatePrefixOffset].ToStringValue()) =>
                ClassifyAggregated(new PropertyExpression($"{all[i - AggregatePrefixOffset].ToStringValue()}:{t.ToStringValue()}")),
            AplToken.Identifier => Classify(new PropertyExpression(t.ToStringValue())),
            _ => new AplTokenClassification(AplTokenKind.Operator, null),
        };
        return new AplTokenSpan(t.Position.Absolute, t.Span.Length, kind, problem);
    }).ToList();

    private static string InWords(string text, TokenList<AplToken> tokens)
    {
        var words = new StringBuilder();
        var at = 0;
        foreach (var token in tokens)
        {
            var word = token.Kind switch
            {
                AplToken.And => AplOperatorSymbols.AndWord,
                AplToken.Or => AplOperatorSymbols.OrWord,
                AplToken.Not => AplOperatorSymbols.NotWord,
                _ => null
            };
            if (word == null || char.IsLetter(text[token.Position.Absolute])) continue;

            words.Append(text, at, token.Position.Absolute - at);
            if (words.Length > 0 && !char.IsWhiteSpace(words[^1]) && words[^1] != '(') words.Append(' ');
            words.Append(word);
            at = token.Position.Absolute + token.Span.Length;
            if (at < text.Length && !char.IsWhiteSpace(text[at]) && text[at] != ')') words.Append(' ');
        }
        return words.Append(text, at, text.Length - at).ToString();
    }
}
