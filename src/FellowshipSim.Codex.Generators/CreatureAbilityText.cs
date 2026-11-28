using System.Globalization;
using System.Text;
using System.Text.Json;
using Fellowship.SDK;
using Fellowship.SDK.Documents;
using Fellowship.SDK.Models;

namespace FellowshipSim.Codex.Generators;

/// <summary>
/// The C# source of a creature ability slot's initializer: <see cref="CreatureGenerator"/> writes one for each entry of a
/// creature's <c>abilities[]</c> that names an ability. The slot's own fields come from the <c>abilities[]</c> entry and the
/// ability's from its record: its cast, range, target policy, hits (the effects with a calculation preset, or with a damage or
/// healing role) and applied effects (every other effect the ability reaches through <c>applies</c>, <c>parts</c> and the
/// <c>applies</c> of those effects). Problems found on the way go to <see cref="Problems"/> as <c>code|message</c> lines.
/// </summary>
internal sealed class CreatureAbilityText(IReadOnlyDictionary<int, AbilityDocument> abilities, IReadOnlyDictionary<int, EffectDocument> effects)
{
    public const string UnknownValue = "CODEX053";
    public const string NoCoefficient = "CODEX054";
    public const string NoPhaseTag = "CODEX055";
    public const string SeveralCoefficients = "CODEX056";

    private static readonly string[] DamageRoles = ["Damage", "Dot", "DoT", "Heal", "Hot"];

    private readonly Dictionary<int, string> _bodies = [];

    /// <summary>The problems found, as <c>code|message</c>.</summary>
    public List<string> Problems { get; } = [];

    /// <summary>The slot's initializer text for <paramref name="entry"/> of <paramref name="creature"/>, indented for a class member list.</summary>
    public string Slot(CreatureDocument creature, CreatureAbility entry)
    {
        int id = entry.Ability.Id;
        abilities.TryGetValue(id, out var ability);
        string phase = entry.Phase ?? "";
        string? tag = (creature.Phases ?? []).FirstOrDefault(p => p.Phase == phase)?.Tag;
        if (tag == null) Problems.Add($"{NoPhaseTag}|Creature {creature.Id} ability {id}: the phase \"{phase}\" has no tag in the creature's phases");

        var s = new StringBuilder("        new()\n        {\n");
        void P(string name, string value) => s.Append("            ").Append(name).Append(" = ").Append(value).Append(",\n");
        P("AbilityId", Int(id));
        if ((ability?.Name ?? entry.Ability.Name) is { Length: > 0 } name) P("AbilityName", Literal(name.Trim()));
        if (tag != null) P("PhaseTag", Literal(tag));
        P("PhaseName", Literal(phase));
        if (entry.Priority is { } priority && priority != 0) P("Priority", Int(priority));
        if (entry.Activation is { } activation)
        {
            if (activation != "TimerBased") P("Activation", $"CreatureActivation.{activation}");
        }
        else Problems.Add($"{UnknownValue}|Creature {creature.Id} ability {id} has no activation");
        if (entry.DifficultyUnlocked is { } unlocked && unlocked > 0) P("DifficultyUnlocked", Int((int)unlocked));
        if (entry.Interruptible == true) P("Interruptible", "true");
        if (entry.EnabledByDefault == false) P("EnabledByDefault", "false");
        if (entry.ActivationTag is { Length: > 0 } activationTag) P("ActivationTag", Literal(activationTag));
        if (entry.PreserveCooldownBetweenPhases == true) P("PreserveCooldownBetweenPhases", "true");
        Timer(s, "InitialCooldown", entry.InitialCooldown, creature.Id, id);
        Timer(s, "Cooldown", entry.Cooldown, creature.Id, id);
        Timer(s, "InterruptCooldown", entry.InterruptCooldown, creature.Id, id);
        Timer(s, "CcCooldown", entry.CCCooldown, creature.Id, id);
        Timer(s, "Padding", entry.PostAbilityPadding, creature.Id, id);
        if (ability != null) s.Append(Body(ability));
        s.Append("        },\n");
        return s.ToString();
    }

    private void Timer(StringBuilder s, string name, PhaseCooldown? timer, int creature, int ability)
    {
        if (timer == null || timer.Type == "Disabled") return;
        string? value = timer.Type switch
        {
            // A value the export leaves out is the asset's default, 0.
            "FixedValue" => $"SlotTimer.Of({Number(timer.Seconds ?? 0)})",
            "RandomRange" => $"SlotTimer.Between({Number(timer.MinSeconds ?? 0)}, {Number(timer.MaxSeconds ?? 0)})",
            "CustomCalculation" when timer.Calculation is { Length: > 0 } calculation => $"SlotTimer.Calculated({Literal(calculation)})",
            _ => null,
        };
        if (value == null)
        {
            Problems.Add($"{UnknownValue}|Creature {creature} ability {ability}: the timer {name} has the type {timer.Type} with the values the type needs missing");
            return;
        }
        s.Append("            ").Append(name).Append(" = ").Append(value).Append(",\n");
    }

    /// <summary>The ability record's part of a slot's initializer; the same text for each creature with the ability.</summary>
    private string Body(AbilityDocument ability)
    {
        if (_bodies.TryGetValue(ability.Id, out var cached)) return cached;
        var s = new StringBuilder();
        void P(string name, string value) => s.Append("            ").Append(name).Append(" = ").Append(value).Append(",\n");
        if (ability.CastTime is { } cast && cast != 0) P("CastTime", Number(cast));
        if (ability.ChannelTime is { } channel && channel != 0) P("ChannelTime", Number(channel));
        if (ability.ChannelTick is { } tick && tick != 0) P("ChannelTick", Number(tick));
        if (ability.Range is { } range) P("Range", Number(range));
        if (ability.Radius is { } radius) P("Radius", Number(radius));
        if (ability.MaxTargets is { } max) P("MaxTargets", Int((int)max));
        if (ability.CastInterruptible is { } castInterruptible) P("CastInterruptible", Bool(castInterruptible));
        if (ability.ChannelInterruptible is { } channelInterruptible) P("ChannelInterruptible", Bool(channelInterruptible));
        if (ability.AutoAttack == true) P("AutoAttack", "true");
        if (ability.Area == true) P("Area", "true");
        if (ability.Projectile == true) P("Projectile", "true");
        if (ability.ChangeTargetOnTaunt == true) P("ChangeTargetOnTaunt", "true");
        if (Target(ability) is { } target) P("Target", target);

        var hits = new List<string>();
        var applies = new List<string>();
        var noCoefficient = new List<int>();
        foreach (int effectId in EffectIds(ability))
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
            s.Append("            Hits =\n            [\n");
            foreach (string hit in hits) s.Append("                ").Append(hit).Append(",\n");
            s.Append("            ],\n");
        }
        if (applies.Count > 0)
        {
            s.Append("            Applies =\n            [\n");
            foreach (string applied in applies) s.Append("                ").Append(applied).Append(",\n");
            s.Append("            ],\n");
        }
        var sub = SubAbilities(ability);
        if (sub.Count > 0) P("SubAbilities", $"[{string.Join(", ", sub.Select(Int))}]");
        return _bodies[ability.Id] = s.ToString();
    }

    private Dictionary<int, List<int>>? _children;

    /// <summary>
    /// The abilities the record names in <c>additionalAbilities</c> and <c>grants</c>, then the abilities whose record has it as
    /// <c>triggeredBy</c> or <c>subcastOf</c>, once each in the order found, the ability itself left out.
    /// </summary>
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
        foreach (var r in ability.AdditionalAbilities ?? []) if (r.Type == EntityType.Ability) Add(r.Id);
        foreach (var r in ability.Grants ?? []) if (r.Type == EntityType.Ability) Add(r.Id);
        foreach (int id in _children.GetValueOrDefault(ability.Id) ?? []) Add(id);
        return ids;
    }

    /// <summary>The effects of the ability: those it applies and those that are its parts, then each one's applied effects, once each in the order found.</summary>
    private IEnumerable<int> EffectIds(AbilityDocument ability)
    {
        var ids = new List<int>();
        void Add(IEnumerable<EntityReference>? references)
        {
            foreach (var r in references ?? [])
            {
                if (r.Type == EntityType.Effect && !ids.Contains(r.Id)) ids.Add(r.Id);
            }
        }
        Add(ability.Applies);
        Add(ability.Parts);
        for (int i = 0; i < ids.Count; i++)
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
            if (selection.ThreatMode is { Length: > 0 } threat && threat != "ThreatSorted") fields.Add($"ThreatMode = CreatureThreatMode.{threat}");
            if (selection.HealthOrder is { Length: > 0 } order && order != "LeastHealthLeft") fields.Add($"HealthOrder = CreatureHealthOrder.{order}");
            if (selection.PreferredRole is { Length: > 0 } role && role != "ROLE_TANK") fields.Add($"PreferredRole = Role.{RoleName(role)}");
            if (selection.PreferredTags is { Count: > 0 } preferred) fields.Add($"PreferredTags = [{string.Join(", ", preferred.Select(Literal))}]");
            if (selection.AvoidedTags is { Count: > 0 } avoided) fields.Add($"AvoidedTags = [{string.Join(", ", avoided.Select(Literal))}]");
            if (selection.MinNumberOfTargets is { } min && min != 1) fields.Add($"MinTargets = {Int((int)min)}");
            if (selection.MaxNumberOfTargets is { } max && max != 1) fields.Add($"MaxTargets = {Int((int)max)}");
        }
        return $"new() {{ {string.Join(", ", fields)} }}";
    }

    private static string RoleName(string role)
    {
        string name = role.StartsWith("ROLE_", StringComparison.Ordinal) ? role.Substring(5) : role;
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
        // A period and a duration of the ability's channel rows are the channel's: the hit lands once at each channel tick.
        bool channelRows = ChannelRow(ability, "channelTick", effect, "period") || ChannelRow(ability, "channelTime", effect, "duration");
        if (!channelRows && effect.Period is { } period) fields.Add($"Period = {Number(period)}");
        if (!channelRows && effect.Duration is { } duration && effect.Infinite != true) fields.Add($"Duration = {Number(duration)}");
        if (effect.MaxStacks is { } stacks) fields.Add($"MaxStacks = {Int(stacks)}");
        return $"new() {{ {string.Join(", ", fields)} }}";
    }

    /// <summary>
    /// True when the effect's <paramref name="effectField"/> has the row of the ability's <paramref name="abilityField"/> in their
    /// <c>fieldSources</c>: the export gives the effect the channel's rows (Sanguine Ritual's effect 3037 has the rows of ability
    /// 2180's channel duration and tick, and its GE <c>GE_MC_BloodSummoner_ChannelSpawnBloodAnimation_TickDamage</c> has no
    /// duration or period; the ability applies it at each channel tick, ubergraph 3306 and 3359).
    /// </summary>
    private static bool ChannelRow(AbilityDocument ability, string abilityField, EffectDocument effect, string effectField) =>
        ability.FieldSources?.GetValueOrDefault(abilityField) is { Rows.Count: > 0 } channel
        && effect.FieldSources?.GetValueOrDefault(effectField) is { Rows.Count: > 0 } own
        && own.Rows.SequenceEqual(channel.Rows, StringComparer.Ordinal);

    private static bool IsHealing(EffectDocument effect) =>
        (effect.EffectTags ?? []).Any(t => t is "EffectType.Healing" or "EffectType.Hot")
        || (effect.Role is { } role && (role.StartsWith("Heal", StringComparison.Ordinal) || role == "Hot"))
        || (effect.CalculationModifiers ?? []).Any(m => (m.Execution ?? "").Contains("Heal", StringComparison.Ordinal));

    /// <summary>
    /// The school and element of the effect's hit. The school is the effect's school tag: a tag at or under
    /// <c>EffectType.Physical</c> first, then one at or under <c>EffectType.Magic</c> (the target formula's school test,
    /// binary 0x145107A70, build 26320967). An effect with neither tag has the first of its own schools, else of the
    /// ability's (Shatterstrike's effect 922). The element is the text after the school's name in those schools.
    /// </summary>
    private static (string? School, string? Element) School(AbilityDocument ability, EffectDocument effect)
    {
        string? text = (effect.Schools ?? []).FirstOrDefault() ?? (ability.Schools ?? []).FirstOrDefault();
        var parts = text?.Split('/');
        string? named = parts?[0].Trim();
        string? element = parts is { Length: > 1 } ? parts[1].Trim() : null;
        var tags = effect.EffectTags ?? [];
        static bool Under(IEnumerable<string> tags, string root) =>
            tags.Any(t => t == root || t.StartsWith(root + ".", StringComparison.Ordinal));
        string? school = Under(tags, "EffectType.Physical") ? "Physical"
            : Under(tags, "EffectType.Magic") ? "Magic"
            : named is "Physical" or "Magic" ? named
            : null;
        return school == null ? (null, null) : (school, element);
    }

    /// <summary>
    /// The coefficient of the effect's hit, the attribute it multiplies, its spread, and the text of the other coefficients the
    /// effect has (<c>Variants</c>). The first of these rules that finds one gives it: the ability's coefficient whose part the
    /// effect's role starts with; a coefficient in the effect's tuning (one the effect's role names, else the one of an attribute's
    /// plain name, else the first, the effect's own before others); the ability's coefficient with no part, or its only one; the
    /// share of maximum health of a user-defined heal.
    /// </summary>
    private (double? Value, string? Attribute, double? Spread, string? Variants) Coefficient(AbilityDocument ability, EffectDocument effect)
    {
        var coefficients = ability.Coefficients ?? [];
        (double? Value, string? Attribute, double? Spread, string? Variants) Of(double value, string? attributeFromName, string? variants)
        {
            var match = coefficients.FirstOrDefault(c => Math.Abs(c.Value - value) < 1e-9);
            string? attribute = match != null ? AttributeName(match.Attribute) : attributeFromName;
            return (value, attribute, match?.Spread, variants);
        }

        // 1. The ability's coefficient whose part the effect's role starts with (Soaked and Unsoaked: UnsoakedDamage), the longest part first.
        var role = effect.Role ?? "";
        if (role.Length > 0)
        {
            var byRole = coefficients.Where(c => c.Part is { Length: > 0 } part && role.StartsWith(part, StringComparison.Ordinal))
                .OrderByDescending(c => c.Part!.Length).FirstOrDefault();
            if (byRole != null) return (byRole.Value, AttributeName(byRole.Attribute), byRole.Spread, null);
        }

        // 2. A coefficient in the effect's tuning, the effect's own before one it has from another record.
        var candidates = (effect.Tuning ?? new Dictionary<string, TuningReference>())
            .Where(t => t.Value.Name is { } n && n.EndsWith("Coefficient", StringComparison.Ordinal) && NumberOf(t.Value.Value) != null)
            .OrderBy(t => t.Value.Owner == null ? 0 : 1)
            .Select(t => (Name: t.Value.Name!, Value: NumberOf(t.Value.Value)!.Value)).ToList();
        if (candidates.Count > 0)
        {
            // The key's words before the attribute (Aoe of AoeStrengthCoefficient) name a role of the effect (AoeDamage).
            var named = candidates.Where(c => KeyPrefix(c.Name) is { Length: > 0 } prefix && role.Length > 0
                && (role.StartsWith(prefix, StringComparison.Ordinal) || prefix.StartsWith(role, StringComparison.Ordinal))).ToList();
            var plain = candidates.Where(c => c.Name is "StrengthCoefficient" or "AgilityCoefficient" or "IntellectCoefficient" or "PrimaryAttributeCoefficient").ToList();
            var chosen = named.Count > 0 ? named[0] : plain.Count > 0 ? plain[0] : candidates[0];
            var others = candidates.Where(c => c.Name != chosen.Name && Math.Abs(c.Value - chosen.Value) > 1e-9).DistinctBy(c => c.Name).ToList();
            string? variants = null;
            if (others.Count > 0)
            {
                Problems.Add($"{SeveralCoefficients}|Ability {ability.Id} effect {effect.Id} has the coefficients {string.Join(", ", candidates.Select(o => $"{o.Name} {Number(o.Value)}"))}; the hit has {chosen.Name} and lists the others as Variants");
                variants = $"[{string.Join(", ", others.Select(o => $"new({Literal(o.Name)}, {Number(o.Value)})"))}]";
            }
            return Of(chosen.Value, AttributeOfKey(chosen.Name), variants);
        }

        // 3. The ability's coefficient with no part, or its one coefficient.
        var unnamed = coefficients.Where(c => c.Part == null).ToList();
        var single = unnamed.Count == 1 ? unnamed[0] : coefficients.Count == 1 ? coefficients[0] : null;
        if (single != null) return (single.Value, AttributeName(single.Attribute), single.Spread, null);

        // The effect's heal of a share of the target's maximum health.
        var userDefined = (effect.CalculationModifiers ?? []).FirstOrDefault(m => (m.Execution ?? "").Contains("UserDefined", StringComparison.Ordinal));
        if (userDefined != null) return (userDefined.Coefficient, "UserDefined", null, null);
        return (null, null, null, null);
    }

    /// <summary>
    /// The attribute a coefficient that names none multiplies (a <c>DamageCoefficient</c> key: Blade of Cithrel's Attack, effect
    /// 896): the first attribute of the effect's <c>scalesOff</c>, <c>UserDefined</c> for a user-defined damage calculation of a
    /// share of maximum health (Blazing Earth, effect 2331), null for none.
    /// </summary>
    private static string? ScaledAttribute(EffectDocument effect)
    {
        foreach (string attribute in effect.ScalesOff ?? [])
        {
            if (attribute is "Strength" or "Agility" or "Intellect" or "PrimaryAttribute") return attribute;
        }
        return (effect.CalculationModifiers ?? []).Any(m => (m.Execution ?? "").Contains("UserDefined", StringComparison.Ordinal)) ? "UserDefined" : null;
    }

    /// <summary>The words of a coefficient's tuning key before its attribute's name (<c>Aoe</c> of <c>AoeStrengthCoefficient</c>); empty for a plain key.</summary>
    private static string KeyPrefix(string key)
    {
        string[] attributes = ["Strength", "Agility", "Intellect", "Int", "PrimaryAttribute", "Primay"];
        int at = attributes.Select(a => key.IndexOf(a, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(0).Min();
        return key.Substring(0, at);
    }

    /// <summary>The attribute a tuning key of a coefficient names (<c>IntCoefficient</c>, <c>AoePrimayDamageCoefficient</c>); null when it names none.</summary>
    private static string? AttributeOfKey(string key) =>
        key.Contains("Strength", StringComparison.Ordinal) ? "Strength"
        : key.Contains("Agility", StringComparison.Ordinal) ? "Agility"
        : key.Contains("Int", StringComparison.Ordinal) ? "Intellect"
        : key.Contains("Prima", StringComparison.Ordinal) ? "PrimaryAttribute"
        : null;

    private string? AttributeName(string attribute)
    {
        switch (attribute)
        {
            case "Strength" or "Agility" or "Intellect" or "PrimaryAttribute": return attribute;
            case "MaxHealth": return "UserDefined";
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
        foreach (string tag in effect.EffectTags ?? [])
        {
            string? member = tag switch
            {
                "EffectType.Stun" => "Stun",
                "EffectType.Dot" => "Dot",
                "EffectType.Debuff" => "Debuff",
                "EffectType.CrowdControl" => "CrowdControl",
                "EffectType.Buff" => "Buff",
                _ => null,
            };
            if (member != null && !tags.Contains($"CreatureEffectTags.{member}")) tags.Add($"CreatureEffectTags.{member}");
        }
        var modifiers = (effect.Modifiers ?? []).Where(m => m.Value != null && (m.Attribute ?? "").Length > 0)
            .Select(m => $"new({Literal(m.Attribute!)}, {(m.Op != null ? Literal(m.Op) : "null")}, {Number(m.Value!.Value)})").ToList();
        return $"new({Int(effect.Id)}, {(effect.Name is { Length: > 0 } name ? Literal(name.Trim()) : "null")}, {(tags.Count > 0 ? string.Join(" | ", tags) : "CreatureEffectTags.None")}, "
            + $"{(effect.Duration is { } d && effect.Infinite != true ? Number(d) : "null")}, {(effect.Period is { } p ? Number(p) : "null")}, "
            + $"{(effect.MaxStacks is { } s ? Int(s) : "null")}, [{string.Join(", ", modifiers)}])";
    }

    public static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static string Bool(bool value) => value ? "true" : "false";

    public static string Literal(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
}
