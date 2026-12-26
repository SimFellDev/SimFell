using FellowshipSim.Core.APL;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Engine;

public sealed class OverrideCheck
{
    private readonly CharacterBuild _build;
    private readonly OverrideNames _names;
    private readonly EngineOverrides _overrides;
    private readonly Dictionary<EngineOverride, OverrideNames?> _changed = [];

    public OverrideCheck(CharacterBuild build, IReadOnlyList<EngineOverride> overrides)
    {
        _build = build;
        _overrides = EngineOverrides.Of(overrides);
        _names = OverrideNames.Of(build, EngineOverrides.Of([.. _overrides.Entries.Where(entry => FieldOf(entry) != null)]));
    }

    public static void ThrowOnProblem(CharacterBuild build, IReadOnlyList<EngineOverride>? overrides)
    {
        if (overrides is not { Count: > 0 }) return;
        var check = new OverrideCheck(build, overrides);
        foreach (var entry in overrides)
        {
            if (check.Problem(entry) is { } problem) throw new SimEngineException($"{EngineOverrideLine.Format(entry)}: {problem.Text}.");
        }
    }

    public static IReadOnlyList<AppliedOverride>? Applied(CharacterBuild build, IReadOnlyList<EngineOverride>? overrides) =>
        overrides is { Count: > 0 } ? new OverrideCheck(build, overrides).Applied() : null;

    public OverrideProblem? Problem(EngineOverride entry)
    {
        if (_names.RecordName(entry.Kind, entry.Record) == null) return new OverrideProblem(OverridePart.Record, RecordProblem(entry));
        if (FieldOf(entry) is { } field && _names.Named(entry.Record) is { Count: > 0 } named) return FieldProblem(entry, field, named);
        if (TunedValueOf(entry) is not { } value)
        {
            var values = _names.Values(entry.Kind, entry.Record).Select(found => found.Name).ToList();
            return new OverrideProblem(OverridePart.Value, values.Count == 0
                ? $"{entry.Record} has no value an override can set"
                : $"'{entry.Value}' is no value of {entry.Record} ({string.Join(", ", values)})");
        }
        if (value.InRange(entry.Amount)) return null;
        return new OverrideProblem(OverridePart.Number, $"'{AbilityFields.Text(entry.Amount)}' is not {value.Range(entry.Amount)}");
    }

    private static AbilityField? FieldOf(EngineOverride entry) => entry.Kind == OverrideKind.Ability ? AbilityFields.Find(entry.Value) : null;

    private TunedValue? TunedValueOf(EngineOverride entry) => _names.Tuned(entry.Kind, entry.Record).FirstOrDefault(value => value.Slug == entry.Value);

    private string RecordProblem(EngineOverride entry)
    {
        if (entry.Kind == OverrideKind.Ability) return $"{_build.Hero} has no ability '{entry.Record}'";
        var outside = OverrideRecord.All.FirstOrDefault(record => record.Kind == entry.Kind && record.IsNamed(entry.Record));
        return outside != null
            ? $"{outside.Name} is not in this build"
            : $"there is no {EngineOverrideLine.KindWords(entry.Kind)} '{entry.Record}'";
    }

    private OverrideProblem? FieldProblem(EngineOverride entry, AbilityField field, IReadOnlyList<AbilityOverride> named)
    {
        if (!AbilityFields.InRange(field, entry.Amount))
        {
            return new OverrideProblem(OverridePart.Number, $"'{AbilityFields.Text(entry.Amount)}' is not {AbilityFields.Range(field)}");
        }
        var defaults = OverrideNames.Defaults(field, named);
        if (defaults.Count == 1)
        {
            return SettingSameValue(entry, field, defaults[0]) is { } other
                ? new OverrideProblem(OverridePart.Value, $"{entry.Value} and {other.Value} set the same value")
                : null;
        }
        var name = (OverrideNames.With(field, named) is [var first, ..] ? first : named[0]).Ability.Name;
        return new OverrideProblem(OverridePart.Value, defaults.Count > 1
            ? $"{name} has several coefficients ({string.Join(", ", defaults.Select(AbilityFields.Text))})"
            : field == AbilityField.DamageMultiplier
                ? $"{name} deals no damage of its own"
                : $"{name} has no {AppliedOverride.ValueText(AbilityFields.Slug(field))} in this build");
    }

    private EngineOverride? SettingSameValue(EngineOverride entry, AbilityField field, double compiled) =>
        _overrides.Entries.Where(other => FieldOf(other) == null && TunedValueOf(other)?.InRange(other.Amount) == true)
            .FirstOrDefault(other => ChangedBy(other) is { } changed && OverrideNames.Defaults(field, changed.Named(entry.Record)) is [var value, ..] && value != compiled);

    private OverrideNames? ChangedBy(EngineOverride entry)
    {
        if (_changed.TryGetValue(entry, out var known)) return known;
        try
        {
            return _changed[entry] = OverrideNames.Of(_build, EngineOverrides.Of([entry]));
        }
        catch (Exception exception) when (exception is ArgumentException or ArithmeticException or InvalidOperationException)
        {
            return _changed[entry] = null;
        }
    }

    private IReadOnlyList<AppliedOverride> Applied()
    {
        var applied = new List<AppliedOverride>();
        foreach (var entry in _overrides.Entries)
        {
            if (Problem(entry) != null) continue;
            var compiled = FieldOf(entry) is { } field && OverrideNames.With(field, _names.Named(entry.Record)) is [var first, ..]
                ? first.Defaults[field]
                : _names.DefaultOf(TunedValueOf(entry)!);
            applied.Add(new AppliedOverride(EngineOverrideLine.Key(entry), _names.RecordName(entry.Kind, entry.Record)!, entry.Value, compiled, entry.Amount));
        }
        return applied;
    }
}
