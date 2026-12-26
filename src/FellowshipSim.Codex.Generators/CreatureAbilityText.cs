using System.Globalization;
using System.Text;
using System.Text.Json;
using Fellowship.SDK;
using Fellowship.SDK.Documents;
using Fellowship.SDK.Models;
using static FellowshipSim.Codex.Generators.ExportMarkers;

namespace FellowshipSim.Codex.Generators;

internal sealed class CreatureAbilityText(IReadOnlyDictionary<int, AbilityDocument> abilities, IReadOnlyDictionary<int, EffectDocument> effects)
{
    public const string UnknownValue = "CODEX053";
    public const string NoCoefficient = "CODEX054";
    public const string NoPhaseTag = "CODEX055";
    public const string SeveralCoefficients = "CODEX056";

    private static readonly string[] DamageRoles = ["Damage", "Dot", "DoT", "Heal", "Hot"];

    private const string TagPrefix = "CustomAssetTags.";
    private const double ComparisonTolerance = 1e-9;
    private const string TimerBasedActivation = "TimerBased";
    private const string DisabledTimer = "Disabled";
    private const string RandomRangeTimer = "RandomRange";
    private const string CustomCalculationTimer = "CustomCalculation";
    private const string DefaultThreatMode = "ThreatSorted";
    private const string DefaultHealthOrder = "LeastHealthLeft";
    private const string RolePrefix = "ROLE_";
    private const string TankRole = RolePrefix + "TANK";
    private const string HealRole = "Heal";
    private const string HotRole = "Hot";
    private const string PhysicalSchool = "Physical";
    private const string MagicSchool = "Magic";
    private const string EffectTypePrefix = "EffectType.";
    private const string HealingEffectTag = EffectTypePrefix + "Healing";
    private const string HotEffectTag = EffectTypePrefix + HotRole;
    private const string PhysicalEffectTag = EffectTypePrefix + PhysicalSchool;
    private const string MagicEffectTag = EffectTypePrefix + MagicSchool;
    private const string StunMember = "Stun";
    private const string DotMember = "Dot";
    private const string DebuffMember = "Debuff";
    private const string CrowdControlMember = "CrowdControl";
    private const string BuffMember = "Buff";
    private const string StunEffectTag = EffectTypePrefix + StunMember;
    private const string DotEffectTag = EffectTypePrefix + DotMember;
    private const string DebuffEffectTag = EffectTypePrefix + DebuffMember;
    private const string CrowdControlEffectTag = EffectTypePrefix + CrowdControlMember;
    private const string BuffEffectTag = EffectTypePrefix + BuffMember;
    private const string StrengthAttribute = "Strength";
    private const string AgilityAttribute = "Agility";
    private const string IntellectAttribute = "Intellect";
    private const string PrimaryAttribute = "PrimaryAttribute";
    private const string UserDefinedAttribute = "UserDefined";
    private const string UserDefinedExecution = "UserDefined";
    private const string MaxHealthAttribute = "MaxHealth";
    private const string CoefficientSuffix = "Coefficient";
    private const char KeySeparator = '.';
    private const char RowTableSeparator = '_';
    private const string StrengthCoefficient = StrengthAttribute + CoefficientSuffix;
    private const string AgilityCoefficient = AgilityAttribute + CoefficientSuffix;
    private const string IntellectCoefficient = IntellectAttribute + CoefficientSuffix;
    private const string PrimaryAttributeCoefficient = PrimaryAttribute + CoefficientSuffix;
    private const string IntellectKeyFragment = "Int";
    private const string PrimaryKeyFragment = "Prima";
    private const string PrimayKeyFragment = "Primay";

    private readonly record struct SchoolElement(string? School, string? Element);

    private readonly record struct CreatureCoefficient(double? Value, string? Attribute, double? Spread, string? Variants);

    private readonly record struct NamedCoefficient(string Name, double Value);


    private readonly Dictionary<int, string> _bodies = [];

    private readonly SortedDictionary<string, string> _targetTags = new(StringComparer.Ordinal);

    public List<string> Problems { get; } = [];

    public IEnumerable<string> TargetTagMembers => _targetTags.Values;

    public static IEnumerable<CreatureAbility> SlotEntries(CreatureDocument creature) =>
        (creature.Abilities ?? []).Where(entry => entry.Ability is { Type: EntityType.Ability });

    public void NameTargetTags(IEnumerable<CreatureDocument> creatures)
    {
        var tags = creatures.SelectMany(SlotEntries)
            .Select(entry => abilities.TryGetValue(entry.Ability.Id, out var ability) ? ability : null)
            .OfType<AbilityDocument>()
            .SelectMany(TargetTagsOf)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(tag => tag, StringComparer.Ordinal);
        foreach (var sharing in tags.GroupBy(TagMember, StringComparer.Ordinal))
        {
            var member = sharing.Key;
            var tag = sharing.First();
            if (sharing.Count() > 1) Problems.Add($"{UnknownValue}|The target tags {string.Join(" and ", sharing)} have one CreatureTag member {member}, and no target rule has them");
            else if (member.Length == 0) Problems.Add($"{UnknownValue}|The target tag {tag} has no letter or digit for a CreatureTag member, and no target rule has it");
            else if (char.IsDigit(member[0])) Problems.Add($"{UnknownValue}|The CreatureTag member name {member} of the target tag {tag} starts with a digit, and no target rule has the tag");
            else _targetTags[tag] = member;
        }
    }

    private static IEnumerable<string> TargetTagsOf(AbilityDocument ability) =>
        ability.TargetAcquisition is { Length: > 0 } && ability.TargetSelection is { Type: { Length: > 0 } } selection
            ? [.. selection.PreferredTags ?? [], .. selection.AvoidedTags ?? []]
            : [];

    private void AddTargetTags(List<string> fields, string name, IEnumerable<string>? tags)
    {
        var members = (tags ?? []).Where(_targetTags.ContainsKey).Select(tag => $"CreatureTag.{_targetTags[tag]}").ToList();
        if (members.Count > 0) fields.Add($"{name} = [{string.Join(", ", members)}]");
    }

    private static string TagMember(string tag)
    {
        var member = new StringBuilder();
        var start = true;
        foreach (var character in tag.StartsWith(TagPrefix, StringComparison.Ordinal) ? tag.Substring(TagPrefix.Length) : tag)
        {
            if (char.IsLetterOrDigit(character))
            {
                member.Append(start ? char.ToUpperInvariant(character) : character);
                start = false;
            }
            else start = true;
        }
        return member.ToString();
    }

    public string Slot(CreatureDocument creature, CreatureAbility entry)
    {
        var id = entry.Ability.Id;
        abilities.TryGetValue(id, out var ability);
        var phase = entry.Phase ?? "";
        var tag = (creature.Phases ?? []).FirstOrDefault(p => p.Phase == phase)?.Tag;
        if (tag == null) Problems.Add($"{NoPhaseTag}|Creature {creature.Id} ability {id}: the phase \"{phase}\" has no tag in the creature's phases");

        var slot = new StringBuilder("        new()\n        {\n");
        void AppendProperty(string name, string value) => slot.Append("            ").Append(name).Append(" = ").Append(value).Append(",\n");
        AppendProperty("AbilityId", Int(id));
        if ((ability?.Name ?? entry.Ability.Name) is { Length: > 0 } name) AppendProperty("AbilityName", Literal(name.Trim()));
        if (tag != null) AppendProperty("PhaseTag", Literal(tag));
        AppendProperty("PhaseName", Literal(phase));
        if (entry.Priority is { } priority && priority != 0) AppendProperty("Priority", Int(priority));
        if (entry.Activation is { } activation)
        {
            if (activation != TimerBasedActivation) AppendProperty("Activation", $"CreatureActivation.{activation}");
        }
        else Problems.Add($"{UnknownValue}|Creature {creature.Id} ability {id} has no activation");
        if (entry.DifficultyUnlocked is { } unlocked && unlocked > 0) AppendProperty("DifficultyUnlocked", Int((int)unlocked));
        if (entry.RequiredPinnacleTier is { Length: > 0 } pinnacleTier) AppendProperty("RequiredPinnacleTier", Literal(pinnacleTier));
        if (entry.Interruptible == true) AppendProperty("Interruptible", CSharpKeywords.True);
        if (entry.EnabledByDefault == false) AppendProperty("EnabledByDefault", CSharpKeywords.False);
        if (entry.ActivationTag is { Length: > 0 } activationTag) AppendProperty("ActivationTag", Literal(activationTag));
        if (entry.PreserveCooldownBetweenPhases == true) AppendProperty("PreserveCooldownBetweenPhases", CSharpKeywords.True);
        Timer(slot, "InitialCooldown", entry.InitialCooldown, creature.Id, id);
        Timer(slot, "Cooldown", entry.Cooldown, creature.Id, id);
        Timer(slot, "InterruptCooldown", entry.InterruptCooldown, creature.Id, id);
        Timer(slot, "CcCooldown", entry.CCCooldown, creature.Id, id);
        Timer(slot, "Padding", entry.PostAbilityPadding, creature.Id, id);
        if (ability != null) slot.Append(Body(ability));
        slot.Append("        },\n");
        return slot.ToString();
    }

    private void Timer(StringBuilder slot, string name, PhaseCooldown? timer, int creature, int ability)
    {
        if (timer == null || timer.Type == DisabledTimer) return;
        var value = timer.Type switch
        {
            FixedValueTimer => $"SlotTimer.Of({Number(timer.Seconds ?? 0)})",
            RandomRangeTimer => $"SlotTimer.Between({Number(timer.MinSeconds ?? 0)}, {Number(timer.MaxSeconds ?? 0)})",
            CustomCalculationTimer when timer.Calculation is { Length: > 0 } calculation => $"SlotTimer.Calculated({Literal(calculation)})",
            _ => null,
        };
        if (value == null)
        {
            Problems.Add($"{UnknownValue}|Creature {creature} ability {ability}: the timer {name} has the type {timer.Type} with the values the type needs missing");
            return;
        }
        slot.Append("            ").Append(name).Append(" = ").Append(value).Append(",\n");
    }

    private string Body(AbilityDocument ability)
    {
        if (_bodies.TryGetValue(ability.Id, out var cached)) return cached;
        var body = new StringBuilder();
        void AppendProperty(string name, string value) => body.Append("            ").Append(name).Append(" = ").Append(value).Append(",\n");
        if (ability.CastTime is { } cast && cast != 0) AppendProperty("CastTime", Number(cast));
        if (ability.ChannelTime is { } channel && channel != 0) AppendProperty("ChannelTime", Number(channel));
        if (ability.ChannelTick is { } tick && tick != 0) AppendProperty("ChannelTick", Number(tick));
        if (ability.Range is { } range) AppendProperty("Range", Number(range));
        if (ability.Radius is { } radius) AppendProperty("Radius", Number(radius));
        if (ability.MaxTargets is { } max) AppendProperty("MaxTargets", Int((int)max));
        if (ability.CastInterruptible is { } castInterruptible) AppendProperty("CastInterruptible", Bool(castInterruptible));
        if (ability.ChannelInterruptible is { } channelInterruptible) AppendProperty("ChannelInterruptible", Bool(channelInterruptible));
        if (ability.AutoAttack == true) AppendProperty("AutoAttack", CSharpKeywords.True);
        if (ability.Area == true) AppendProperty("Area", CSharpKeywords.True);
        if (ability.Projectile == true) AppendProperty("Projectile", CSharpKeywords.True);
        if (ability.ChangeTargetOnTaunt == true) AppendProperty("ChangeTargetOnTaunt", CSharpKeywords.True);
        if (Target(ability) is { } target) AppendProperty("Target", target);

        var hits = new List<string>();
        var applies = new List<string>();
        var noCoefficient = new List<int>();
        foreach (var effectId in EffectIds(ability))
        {
            if (!effects.TryGetValue(effectId, out var effect)) continue;
            if (IsHit(effect)) hits.Add(Hit(ability, effect, noCoefficient));
            else applies.Add(Applied(effect));
        }
        if (noCoefficient.Count > 0)
        {
            Problems.Add($"{NoCoefficient}|Ability {ability.Id} has hits with no coefficient: effects {string.Join(", ", noCoefficient)}");
        }
        if (hits.Count > 0)
        {
            body.Append("            Hits =\n            [\n");
            foreach (var hit in hits) body.Append("                ").Append(hit).Append(",\n");
            body.Append("            ],\n");
        }
        if (applies.Count > 0)
        {
            body.Append("            Applies =\n            [\n");
            foreach (var applied in applies) body.Append("                ").Append(applied).Append(",\n");
            body.Append("            ],\n");
        }
        var sub = SubAbilities(ability);
        if (sub.Count > 0) AppendProperty("SubAbilities", $"[{string.Join(", ", sub.Select(Int))}]");
        return _bodies[ability.Id] = body.ToString();
    }

    private Dictionary<int, List<int>>? _children;

    private List<int> SubAbilities(AbilityDocument ability)
    {
        if (_children == null)
        {
            _children = [];
            foreach (var other in abilities.Values.OrderBy(a => a.Id))
            {
                foreach (var parent in new[] { other.TriggeredBy, other.SubcastOf })
                {
                    if (parent is not { Type: EntityType.Ability }) continue;
                    if (!_children.TryGetValue(parent.Id, out var list)) _children[parent.Id] = list = [];
                    list.Add(other.Id);
                }
            }
        }
        var ids = new List<int>();
        void Add(int id)
        {
            if (id != ability.Id && !ids.Contains(id)) ids.Add(id);
        }
        foreach (var reference in ability.AdditionalAbilities ?? []) if (reference.Type == EntityType.Ability) Add(reference.Id);
        foreach (var reference in ability.Grants ?? []) if (reference.Type == EntityType.Ability) Add(reference.Id);
        foreach (var id in _children.GetValueOrDefault(ability.Id) ?? []) Add(id);
        return ids;
    }

    private IEnumerable<int> EffectIds(AbilityDocument ability)
    {
        var ids = new List<int>();
        void Add(IEnumerable<EntityReference>? references)
        {
            foreach (var reference in references ?? [])
            {
                if (reference.Type == EntityType.Effect && !ids.Contains(reference.Id)) ids.Add(reference.Id);
            }
        }
        Add(ability.Applies);
        Add(ability.Parts);
        for (var i = 0; i < ids.Count; i++)
        {
            if (effects.TryGetValue(ids[i], out var effect)) Add(effect.Applies);
        }
        return ids;
    }

    private static bool IsHit(EffectDocument effect) =>
        effect.CalculationPreset != null || (effect.Role != null && DamageRoles.Contains(effect.Role, StringComparer.Ordinal));

    private string? Target(AbilityDocument ability)
    {
        var selection = ability.TargetSelection;
        if (ability.TargetAcquisition is not { Length: > 0 } acquisition)
        {
            if (selection != null) Problems.Add($"{UnknownValue}|Ability {ability.Id} has a target selection and no target acquisition");
            return null;
        }
        var fields = new List<string> { $"Acquisition = CreatureTargetAcquisition.{acquisition}" };
        if (selection is { Type: { Length: > 0 } type })
        {
            fields.Add($"Selection = CreatureTargetSelection.{type}");
            if (selection.Blueprint is { Length: > 0 } blueprint) fields.Add($"SelectionBlueprint = {Literal(blueprint)}");
            if (selection.ThreatMode is { Length: > 0 } threat && threat != DefaultThreatMode) fields.Add($"ThreatMode = CreatureThreatMode.{threat}");
            if (selection.HealthOrder is { Length: > 0 } order && order != DefaultHealthOrder) fields.Add($"HealthOrder = CreatureHealthOrder.{order}");
            if (selection.PreferredRole is { Length: > 0 } role && role != TankRole) fields.Add($"PreferredRole = Role.{RoleName(role)}");
            AddTargetTags(fields, "PreferredTags", selection.PreferredTags);
            AddTargetTags(fields, "AvoidedTags", selection.AvoidedTags);
            if (selection.MinNumberOfTargets is { } min && min != 1) fields.Add($"MinTargets = {Int((int)min)}");
            if (selection.MaxNumberOfTargets is { } max && max != 1) fields.Add($"MaxTargets = {Int((int)max)}");
        }
        return $"new() {{ {string.Join(", ", fields)} }}";
    }

    private static string RoleName(string role)
    {
        var name = role.StartsWith(RolePrefix, StringComparison.Ordinal) ? role.Substring(RolePrefix.Length) : role;
        return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant();
    }

    private string Hit(AbilityDocument ability, EffectDocument effect, List<int> noCoefficient)
    {
        var fields = new List<string> { $"EffectId = {Int(effect.Id)}" };
        if (effect.Name is { Length: > 0 } name) fields.Add($"Name = {Literal(name.Trim())}");
        if (IsHealing(effect)) fields.Add("Healing = true");

        var coefficient = Coefficient(ability, effect);
        if (coefficient.Value is { } value)
        {
            fields.Add($"Coefficient = {Number(value)}");
            if ((coefficient.Attribute ?? ScaledAttribute(effect)) is { } attribute) fields.Add($"Attribute = CreatureAttribute.{attribute}");
            if (coefficient.Spread is { } spread) fields.Add($"Spread = {Number(spread)}");
            if (coefficient.Variants != null) fields.Add($"Variants = {coefficient.Variants}");
        }
        else noCoefficient.Add(effect.Id);

        var (school, element) = School(ability, effect);
        if (school != null) fields.Add($"School = DamageSchool.{school}");
        if (element != null) fields.Add($"Element = {Literal(element)}");
        if (effect.CalculationPreset is { Length: > 0 } preset) fields.Add($"CalculationPreset = {Literal(preset)}");
        var channelRows = ChannelRow(ability, "channelTick", effect, "period") || ChannelRow(ability, "channelTime", effect, "duration");
        if (!channelRows && effect.Period is { } period) fields.Add($"Period = {Number(period)}");
        if (!channelRows && effect.Duration is { } duration && effect.Infinite != true) fields.Add($"Duration = {Number(duration)}");
        if (effect.MaxStacks is { } stacks) fields.Add($"MaxStacks = {Int(stacks)}");
        return $"new() {{ {string.Join(", ", fields)} }}";
    }

    private static bool ChannelRow(AbilityDocument ability, string abilityField, EffectDocument effect, string effectField) =>
        ability.FieldSources?.GetValueOrDefault(abilityField) is { Rows.Count: > 0 } channel
        && effect.FieldSources?.GetValueOrDefault(effectField) is { Rows.Count: > 0 } own
        && own.Rows.SequenceEqual(channel.Rows, StringComparer.Ordinal);

    private static bool IsHealing(EffectDocument effect) =>
        (effect.EffectTags ?? []).Any(t => t is HealingEffectTag or HotEffectTag)
        || (effect.Role is { } role && (role.StartsWith(HealRole, StringComparison.Ordinal) || role == HotRole))
        || (effect.CalculationModifiers ?? []).Any(m => (m.Execution ?? "").Contains(HealRole, StringComparison.Ordinal));

    private static SchoolElement School(AbilityDocument ability, EffectDocument effect)
    {
        var text = (effect.Schools ?? []).FirstOrDefault() ?? (ability.Schools ?? []).FirstOrDefault();
        var parts = text?.Split('/');
        var named = parts?[0].Trim();
        var element = parts is { Length: > 1 } ? parts[1].Trim() : null;
        var tags = effect.EffectTags ?? [];
        static bool Under(IEnumerable<string> tags, string root) =>
            tags.Any(t => t == root || t.StartsWith(root + ".", StringComparison.Ordinal));
        var school = Under(tags, PhysicalEffectTag) ? PhysicalSchool
            : Under(tags, MagicEffectTag) ? MagicSchool
            : named is PhysicalSchool or MagicSchool ? named
            : null;
        return school == null ? default : new SchoolElement(school, element);
    }

    private CreatureCoefficient Coefficient(AbilityDocument ability, EffectDocument effect)
    {
        var coefficients = ability.Coefficients ?? [];
        CreatureCoefficient Of(double value, string? attributeFromName, string? variants)
        {
            var match = coefficients.FirstOrDefault(c => Math.Abs(c.Value - value) < ComparisonTolerance);
            var attribute = match != null ? AttributeName(match.Attribute) : attributeFromName;
            return new CreatureCoefficient(value, attribute, match?.Spread, variants);
        }

        var role = effect.Role ?? "";
        if (role.Length > 0)
        {
            var byRole = coefficients.Where(c => c.Part is { Length: > 0 } part && role.StartsWith(part, StringComparison.Ordinal))
                .OrderByDescending(c => c.Part!.Length).FirstOrDefault();
            if (byRole != null) return new CreatureCoefficient(byRole.Value, AttributeName(byRole.Attribute), byRole.Spread, null);
        }

        var candidates = (effect.Tuning ?? new Dictionary<string, TuningReference>())
            .Where(t => t.Value.Name is { } tuningName && tuningName.EndsWith(CoefficientSuffix, StringComparison.Ordinal) && NumberOf(t.Value.Value) != null)
            .OrderBy(t => t.Value.Owner == null ? 0 : 1)
            .ThenBy(t => t.Key.Split(KeySeparator)[0].Contains(RowTableSeparator) ? 1 : 0)
            .Select(t => new NamedCoefficient(t.Value.Name!, NumberOf(t.Value.Value)!.Value)).ToList();
        if (candidates.Count > 0)
        {
            var named = candidates.Where(c => KeyPrefix(c.Name) is { Length: > 0 } prefix && role.Length > 0
                && (role.StartsWith(prefix, StringComparison.Ordinal) || prefix.StartsWith(role, StringComparison.Ordinal))).ToList();
            var plain = candidates.Where(c => c.Name is StrengthCoefficient or AgilityCoefficient or IntellectCoefficient or PrimaryAttributeCoefficient).ToList();
            var chosen = named.Count > 0 ? named[0] : plain.Count > 0 ? plain[0] : candidates[0];
            var others = candidates.Where(c => c.Name != chosen.Name && Math.Abs(c.Value - chosen.Value) > ComparisonTolerance).DistinctBy(c => c.Name).ToList();
            string? variants = null;
            if (others.Count > 0)
            {
                Problems.Add($"{SeveralCoefficients}|Ability {ability.Id} effect {effect.Id} has the coefficients {string.Join(", ", candidates.Select(o => $"{o.Name} {Number(o.Value)}"))}; the hit has {chosen.Name} and lists the others as Variants");
                variants = $"[{string.Join(", ", others.Select(o => $"new({Literal(o.Name)}, {Number(o.Value)})"))}]";
            }
            return Of(chosen.Value, AttributeOfKey(chosen.Name), variants);
        }

        var unnamed = coefficients.Where(c => c.Part == null).ToList();
        var single = unnamed.Count == 1 ? unnamed[0] : coefficients.Count == 1 ? coefficients[0] : null;
        if (single != null) return new CreatureCoefficient(single.Value, AttributeName(single.Attribute), single.Spread, null);

        var userDefined = (effect.CalculationModifiers ?? []).FirstOrDefault(m => (m.Execution ?? "").Contains(UserDefinedExecution, StringComparison.Ordinal));
        if (userDefined != null) return new CreatureCoefficient(userDefined.Coefficient, UserDefinedAttribute, null, null);
        return default;
    }

    private static string? ScaledAttribute(EffectDocument effect)
    {
        foreach (var attribute in effect.ScalesOff ?? [])
        {
            if (attribute is StrengthAttribute or AgilityAttribute or IntellectAttribute or PrimaryAttribute) return attribute;
        }
        return (effect.CalculationModifiers ?? []).Any(m => (m.Execution ?? "").Contains(UserDefinedExecution, StringComparison.Ordinal)) ? UserDefinedAttribute : null;
    }

    private static string KeyPrefix(string key)
    {
        string[] attributes = [StrengthAttribute, AgilityAttribute, IntellectAttribute, IntellectKeyFragment, PrimaryAttribute, PrimayKeyFragment];
        var at = attributes.Select(a => key.IndexOf(a, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(0).Min();
        return key.Substring(0, at);
    }

    private static string? AttributeOfKey(string key) =>
        key.Contains(StrengthAttribute, StringComparison.Ordinal) ? StrengthAttribute
        : key.Contains(AgilityAttribute, StringComparison.Ordinal) ? AgilityAttribute
        : key.Contains(IntellectKeyFragment, StringComparison.Ordinal) ? IntellectAttribute
        : key.Contains(PrimaryKeyFragment, StringComparison.Ordinal) ? PrimaryAttribute
        : null;

    private string? AttributeName(string attribute)
    {
        switch (attribute)
        {
            case StrengthAttribute or AgilityAttribute or IntellectAttribute or PrimaryAttribute: return attribute;
            case MaxHealthAttribute: return UserDefinedAttribute;
            default:
                Problems.Add($"{UnknownValue}|The coefficient attribute {attribute} is no member of CreatureAttribute");
                return null;
        }
    }

    private static double? NumberOf(object? value) =>
        value is JsonElement { ValueKind: JsonValueKind.Number } element ? element.GetDouble() : null;

    private static string Applied(EffectDocument effect)
    {
        var tags = new List<string>();
        foreach (var tag in effect.EffectTags ?? [])
        {
            var member = tag switch
            {
                StunEffectTag => StunMember,
                DotEffectTag => DotMember,
                DebuffEffectTag => DebuffMember,
                CrowdControlEffectTag => CrowdControlMember,
                BuffEffectTag => BuffMember,
                _ => null,
            };
            if (member != null && !tags.Contains($"CreatureEffectTags.{member}")) tags.Add($"CreatureEffectTags.{member}");
        }
        var modifiers = (effect.Modifiers ?? []).Where(m => m.Value != null && (m.Attribute ?? "").Length > 0)
            .Select(m => $"new({Literal(m.Attribute!)}, {(m.Op != null ? Literal(m.Op) : CSharpKeywords.Null)}, {Number(m.Value!.Value)})").ToList();
        return $"new({Int(effect.Id)}, {(effect.Name is { Length: > 0 } name ? Literal(name.Trim()) : CSharpKeywords.Null)}, {(tags.Count > 0 ? string.Join(" | ", tags) : "CreatureEffectTags.None")}, "
            + $"{(effect.Duration is { } duration && effect.Infinite != true ? Number(duration) : CSharpKeywords.Null)}, {(effect.Period is { } period ? Number(period) : CSharpKeywords.Null)}, "
            + $"{(effect.MaxStacks is { } stacks ? Int(stacks) : CSharpKeywords.Null)}, [{string.Join(", ", modifiers)}])";
    }

    public static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static string Bool(bool value) => value ? CSharpKeywords.True : CSharpKeywords.False;

    public static string Literal(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
}
