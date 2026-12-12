using FellowshipSim.Core.APL;
using FellowshipSim.Engine;
using FellowshipSim.UI.Services;

namespace FellowshipSim.UI.Apl;

public sealed class SavedActionLists(ActionListStore store, ISimEngine engine, Visitor visitor)
{
    public async Task<IReadOnlyList<ActionListEntry>> ListAsync(CancellationToken ct = default)
    {
        var heroes = await engine.GetHeroesAsync(ct);
        var saved = await store.ListAsync(visitor, heroes, ct);
        return saved.Concat(heroes.SelectMany(hero => DefaultActionLists.Names(hero).Select(name => new ActionListEntry(hero, name, BuiltIn: true))))
            .OrderBy(e => e.Hero).ThenBy(e => e.BuiltIn ? 0 : 1).ToList();
    }

    public async Task<SavedActionList> ReadAsync(ActionListEntry entry, CancellationToken ct = default)
    {
        var known = await HeroNamed(entry.Hero, ct) ?? throw new KeyNotFoundException($"No hero named {entry.Hero}.");
        var text = AplPaths.MigrateText(
            (entry.BuiltIn ? DefaultActionLists.Read(known, entry.Name) : await store.ReadAsync(visitor, entry with { Hero = known }, ct))
            ?? throw new KeyNotFoundException($"No action list named {entry.Name}."));
        try
        {
            return new SavedActionList(text, (await engine.ParseActionListAsync(text, ct)).Actions, null);
        }
        catch (SimEngineException exception)
        {
            return new SavedActionList(text, null, exception.Message);
        }
    }

    public async Task<ActionListEntry> SaveAsync(string hero, string name, IReadOnlyList<Core.APL.AplDocumentAction> actions, CancellationToken ct = default)
    {
        var known = await HeroNamed(hero, ct) ?? throw new KeyNotFoundException($"No hero named {hero}.");
        if (!ActionListStore.IsValidName(name))
        {
            throw new ActionListNotSavedException("Name the list with letters, digits, spaces, '_' or '-' (up to 64 characters).", []);
        }
        var written = await engine.WriteActionListAsync(actions, ct);
        if (written.Text is not { } text) throw new ActionListNotSavedException("Fix the marked fields first.", written.Errors);
        await store.SaveAsync(visitor, known, name, text, ct);
        return new ActionListEntry(known, name);
    }

    public Task DeleteAsync(ActionListEntry entry, CancellationToken ct = default)
    {
        if (entry.Shared || entry.BuiltIn) throw new InvalidOperationException($"{entry.Name} is not one of your lists, so it stays.");
        return store.DeleteAsync(visitor, entry.Hero, entry.Name, ct);
    }

    private async Task<string?> HeroNamed(string hero, CancellationToken ct) =>
        (await engine.GetHeroesAsync(ct)).FirstOrDefault(h => h.Equals(hero, StringComparison.OrdinalIgnoreCase));
}
