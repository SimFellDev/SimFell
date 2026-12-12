using System.Text.Json;
using Fellowship.SDK.Documents;

namespace FellowshipSim.Codex.Generators;

internal static class FieldTuning
{
    private const string ConstantsRow = "ConstantsRow";

    public static Dictionary<string, List<string>> KeysOf(EntityDocument record, IEnumerable<string> fields, EntityDocument tuned)
    {
        var keysByRow = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var source in (tuned.FieldSources ?? new Dictionary<string, Fellowship.SDK.Models.FieldSource>()).Values)
        {
            if (source.Kind != ConstantsRow || source.Rows.Count != 1 || source.Tuning is not { Count: > 0 } keys) continue;
            var single = keys.Where(k => tuned.Tuning != null && tuned.Tuning.TryGetValue(k, out var reference)
                && reference.Value is JsonElement { ValueKind: not JsonValueKind.Array }).ToList();
            if (single.Count == 0) continue;
            if (!keysByRow.TryGetValue(source.Rows[0], out var row)) keysByRow[source.Rows[0]] = row = [];
            row.AddRange(single.Where(k => !row.Contains(k)));
        }

        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            if (record.FieldSources?.GetValueOrDefault(field) is { Kind: ConstantsRow, Rows.Count: 1 } source
                && keysByRow.TryGetValue(source.Rows[0], out var keys))
            {
                result[field] = keys;
            }
        }
        return result;
    }
}
