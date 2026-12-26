using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed class ModifierValueLibrary(IBlobStore store)
{
    public const int MostKept = 40;

    private readonly SemaphoreSlim _file = new(1, 1);

    private sealed record ValueRow(Modifier Modifier, double Value);

    private sealed record SavedValues(string Key, IReadOnlyList<ValueRow> Values);

    public IModifierValueStore For(Visitor visitor) => new VisitorValues(this, visitor.Key(DataFolderNames.ModifierValuesFile));

    private async Task<T> WithFileAsync<T>(Func<Task<T>> use, CancellationToken ct)
    {
        await _file.WaitAsync(ct);
        try
        {
            return await use();
        }
        finally
        {
            _file.Release();
        }
    }

    private async Task<IReadOnlyList<SavedValues>> ReadAsync(string file, CancellationToken ct)
    {
        if (await store.ReadAsync(file, ct) is not { } json) return [];
        try
        {
            return JsonSerializer.Deserialize<List<SavedValues>>(json, JsonSerializerOptions.Web) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async Task<SavedValues> WriteAsync(string file, SavedValues values, CancellationToken ct)
    {
        var kept = (await ReadAsync(file, ct)).Where(s => s.Key != values.Key).Take(MostKept - 1);
        await store.WriteAsync(file, JsonSerializer.Serialize<IReadOnlyList<SavedValues>>([values, .. kept], JsonSerializerOptions.Web), ct);
        return values;
    }

    private sealed class VisitorValues(ModifierValueLibrary library, string file) : IModifierValueStore
    {
        public async Task<IReadOnlyDictionary<Modifier, double>?> FindAsync(string key, CancellationToken ct = default) =>
            (await library.WithFileAsync(() => library.ReadAsync(file, ct), ct)).FirstOrDefault(s => s.Key == key)?.Values.ToDictionary(v => v.Modifier, v => v.Value);

        public Task SaveAsync(string key, IReadOnlyDictionary<Modifier, double> values, CancellationToken ct = default) =>
            library.WithFileAsync(() => library.WriteAsync(file, new SavedValues(key, [.. values.Select(v => new ValueRow(v.Key, v.Value))]), ct), ct);
    }
}
