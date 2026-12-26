using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Engine;

public sealed class OverrideNames
{
    private readonly Hero _hero;
    private readonly IReadOnlyList<OverrideRecord> _records;

    private OverrideNames(Hero hero)
    {
        _hero = hero;
        _records = [.. OverrideRecord.All.Where(record => record.IsIn(hero.Tunings))];
    }

    public static OverrideNames Of(CharacterBuild build, EngineOverrides? overrides = null) =>
        new(HeroImporter.ImportForSheet(build, (overrides ?? EngineOverrides.None).WithEveryRecord()));

    public IReadOnlyList<OverrideRecordName> Records(OverrideKind kind)
    {
        var abilities = kind == OverrideKind.Ability
            ? _hero.AbilityOverrides.Select(found => new RecordTitle(AplNames.Slug(found.Ability.Name), found.Ability.Name))
            : [];
        return
        [
            .. abilities.Concat(_records.Where(record => record.Kind == kind && record.Values.Count > 0).Select(record => new RecordTitle(record.Slug, record.Name)))
                .DistinctBy(record => record.Slug)
                .Select(record => new OverrideRecordName(record.Slug, record.Name, Values(kind, record.Slug)))
                .Where(record => record.Values.Count > 0),
        ];
    }

    public string? RecordName(OverrideKind kind, string record) =>
        kind == OverrideKind.Ability && Named(record) is [var found, ..] ? found.Ability.Name : RecordsNamed(kind, record).FirstOrDefault()?.Name;

    public IReadOnlyList<OverrideValueName> Values(OverrideKind kind, string record)
    {
        var values = Tuned(kind, record).Select(value => new OverrideValueName(value.Slug, DefaultOf(value), value.Least, value.Most, value.IsWhole));
        if (kind != OverrideKind.Ability) return [.. values.DistinctBy(value => value.Name)];
        var named = Named(record);
        var fields = AbilityFields.All.Select(field => new FieldDefaults(field, Defaults(field, named))).Where(found => found.Defaults.Count == 1)
            .Select(found => new OverrideValueName(AbilityFields.Slug(found.Field), found.Defaults[0], 0, AbilityFields.Most(found.Field), AbilityFields.IsWhole(found.Field)));
        return [.. fields.Concat(values).DistinctBy(value => value.Name)];
    }

    internal IReadOnlyList<AbilityOverride> Named(string record) => [.. _hero.AbilityOverrides.Where(found => AplNames.NamesAbility(record, found.Ability))];

    internal IEnumerable<TunedValue> Tuned(OverrideKind kind, string record) => RecordsNamed(kind, record).SelectMany(found => found.Values);

    internal double DefaultOf(TunedValue value)
    {
        var defaults = value.Defaults;
        return value.IsByRank ? defaults[Math.Clamp(RankOf(value.Record), 1, defaults.Count) - 1] : defaults[0];
    }

    internal static IReadOnlyList<double> Defaults(AbilityField field, IReadOnlyList<AbilityOverride> named)
    {
        var defaults = With(field, named).Select(found => found.Defaults[field]);
        return field == AbilityField.Coefficient ? [.. defaults.Distinct()] : [.. defaults.Take(1)];
    }

    internal static IReadOnlyList<AbilityOverride> With(AbilityField field, IReadOnlyList<AbilityOverride> named) =>
        [.. named.Where(found => HasUse(found, field))];

    private IEnumerable<OverrideRecord> RecordsNamed(OverrideKind kind, string record) => _records.Where(found => found.Kind == kind && found.IsNamed(record));

    private int RankOf(Type record) =>
        _hero.Augmentations.FirstOrDefault(record.IsInstanceOfType)?.Rank ?? _hero.Glyphs.FirstOrDefault(record.IsInstanceOfType)?.Rank ?? 1;

    private static bool HasUse(AbilityOverride found, AbilityField field) => field switch
    {
        AbilityField.DamageMultiplier => found.Ability.DealsOwnDamage,
        AbilityField.CastTime => found.Ability.UsesCastTime && found.Defaults.ContainsKey(field),
        _ => found.Defaults.ContainsKey(field),
    };

    private readonly record struct RecordTitle(string Slug, string Name);

    private readonly record struct FieldDefaults(AbilityField Field, IReadOnlyList<double> Defaults);
}
