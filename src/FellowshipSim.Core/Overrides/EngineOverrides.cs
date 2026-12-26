using FellowshipSim.Core.APL;

namespace FellowshipSim.Core.Overrides;

public sealed class EngineOverrides
{
    internal bool HasEveryRecord { get; }

    private EngineOverrides(IReadOnlyList<EngineOverride> entries, bool hasEveryRecord = false)
    {
        Entries = entries;
        HasEveryRecord = hasEveryRecord;
    }

    public static EngineOverrides None { get; } = new([]);

    public IReadOnlyList<EngineOverride> Entries { get; }

    public static EngineOverrides Of(IReadOnlyList<EngineOverride>? entries)
    {
        if (entries is not { Count: > 0 }) return None;
        var kept = new List<EngineOverride>();
        foreach (var entry in entries)
        {
            kept.RemoveAll(earlier => NamesSameValue(earlier, entry));
            kept.Add(entry);
        }
        return new EngineOverrides(kept);
    }

    public EngineOverrides WithEveryRecord() => new(Entries, hasEveryRecord: true);

    public AbilityOverride? ForAbility(Ability ability)
    {
        Dictionary<AbilityField, double>? amounts = HasEveryRecord ? [] : null;
        foreach (var entry in Entries)
        {
            if (entry.Kind != OverrideKind.Ability || !AplNames.NamesAbility(entry.Record, ability)) continue;
            amounts ??= [];
            if (AbilityFields.Find(entry.Value) is { } field && AbilityFields.InRange(field, entry.Amount)) amounts[field] = entry.Amount;
        }
        return amounts == null ? null : new AbilityOverride(ability, amounts);
    }

    private static bool NamesSameValue(EngineOverride first, EngineOverride second) =>
        first.Kind == second.Kind && first.Value == second.Value && AplNames.SameName(first.Record, second.Record);
}
