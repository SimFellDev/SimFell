using System.Globalization;
using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.UI.Pages;

public sealed class DungeonEditor
{
    private readonly HashSet<string> _open = [];

    public IReadOnlySet<string> Open => _open;

    public int? DragFrom { get; set; }

    public void Toggle(string name)
    {
        if (!_open.Remove(name)) _open.Add(name);
    }

    public void CloseAll() => _open.Clear();

    public IReadOnlyList<DungeonPull> Insert(IReadOnlyList<DungeonPull> pulls, int index, DungeonPull pull)
    {
        string name = Enumerable.Range(1, pulls.Count + 1).Select(n => n.ToString(CultureInfo.InvariantCulture))
            .First(n => pulls.All(p => p.Name != n));
        var order = pulls.ToList();
        order.Insert(index, pull with { Name = name });
        _open.Add(name);
        return order;
    }

    public IReadOnlyList<DungeonPull> Remove(IReadOnlyList<DungeonPull> pulls, int index)
    {
        string name = pulls[index].Name;
        _open.Remove(name);
        return pulls.Where((_, i) => i != index).Select(p => p with
        {
            ChainWith = p.ChainWith == name ? null : p.ChainWith,
            Join = p.Join?.Pull == name ? null : p.Join,
        }).ToList();
    }

    public IReadOnlyList<DungeonPull> Move(IReadOnlyList<DungeonPull> pulls, int from, int to)
    {
        var order = pulls.ToList();
        var pull = order[from];
        order.RemoveAt(from);
        order.Insert(to, pull);
        return order;
    }

    public IReadOnlyList<DungeonPull> Rename(IReadOnlyList<DungeonPull> pulls, int index, string name)
    {
        string old = pulls[index].Name;
        if (_open.Remove(old)) _open.Add(name);
        return pulls.Select((p, i) => p with
        {
            Name = i == index ? name : p.Name,
            ChainWith = p.ChainWith == old ? name : p.ChainWith,
            Join = p.Join is { } j && j.Pull == old ? j with { Pull = name } : p.Join,
        }).ToList();
    }
}
