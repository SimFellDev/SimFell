namespace FellowshipSim.Core.Domain;

public sealed record ResourceDef(string Name, double Max, double Initial = 0)
{
    public string AplName => AplNames.GetOrAdd(Name, n => n.ToLowerInvariant().Replace(' ', '_').Replace("'", ""));
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> AplNames = new();
    public IReadOnlyList<string> Aliases { get; init; } = [];
}

public class ResourceState
{
    public double Max { get; set; }
    public double Current { get; set; }
    public double Initial { get; set; }

    public ResourceState(double max, double initial)
    {
        Max = max;
        Current = initial;
        Initial = initial;
    }

    public void Reset() => Current = Initial;
}

public class ResourcePool
{
    private readonly Dictionary<ResourceDef, ResourceState> _resources = new();
    private (ResourceDef Type, ResourceState State)[] _byReference = [];

    private bool TryGet(ResourceDef type, out ResourceState state)
    {
        foreach (var (known, knownState) in _byReference)
        {
            if (!ReferenceEquals(known, type)) continue;
            state = knownState;
            return true;
        }
        return _resources.TryGetValue(type, out state!);
    }

    private void Set(ResourceDef type, ResourceState state)
    {
        _resources[type] = state;
        _byReference = _resources.Select(kv => (kv.Key, kv.Value)).ToArray();
    }

    public void Register(ResourceDef type, double max, double initial)
    {
        Set(type, new ResourceState(max, initial));
    }

    public void Add(ResourceDef type, double amount)
    {
        if (TryGet(type, out var res))
        {
            res.Current = Math.Min(res.Max, res.Current + amount);
        }
    }

    public bool Consume(ResourceDef type, double amount)
    {
        if (TryGet(type, out var res) && res.Current >= amount)
        {
            res.Current -= amount;
            return true;
        }
        return false;
    }

    public ResourceState Get(ResourceDef type)
    {
        if (!TryGet(type, out var res))
        {
            res = new ResourceState(100, 0);
            Set(type, res);
        }
        return res;
    }

    public void Reset()
    {
        foreach (var res in _resources.Values)
        {
            res.Reset();
        }
    }

    public Dictionary<ResourceDef, double> CreateSnapshot()
    {
        var dict = new Dictionary<ResourceDef, double>();
        foreach (var (k, v) in _resources)
        {
            dict[k] = v.Current;
        }
        return dict;
    }

    public void RestoreSnapshot(Dictionary<ResourceDef, double> snapshot)
    {
        foreach (var (k, v) in snapshot)
        {
            if (TryGet(k, out var state))
            {
                state.Current = v;
            }
            else
            {
                Set(k, new ResourceState(100, v));
            }
        }
    }
}

