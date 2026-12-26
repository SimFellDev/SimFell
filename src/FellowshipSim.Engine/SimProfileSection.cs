namespace FellowshipSim.Engine;

internal sealed class SimProfileSection(string name, int line, SimProfileSection? source, bool namesSource)
{
    public string Name { get; } = name;

    public int Line { get; } = line;

    public List<SimProfileFileLine> Own { get; } = [];

    public CopyLine Copy => new(Name, namesSource ? source?.Name : null);

    public bool AddsToNoActions => source != null && source.Lines().All(l => l.Kind != SimProfileLineKind.Action);

    public IReadOnlyList<SimProfileFileLine> Lines()
    {
        if (source == null) return Own;
        var replaced = Own.Where(l => l.Kind is SimProfileLineKind.Character or SimProfileLineKind.Action && !l.Adds).Select(l => l.Key).ToHashSet();
        var overrides = Own.Where(l => l.Kind == SimProfileLineKind.Override).ToList();
        var kept = source.Lines().Where(l => l.Kind switch
        {
            SimProfileLineKind.Character or SimProfileLineKind.Action => !replaced.Contains(l.Key),
            SimProfileLineKind.Override => !overrides.Any(own => EngineOverrideLine.NamesSameValue(own.Key, l.Key)),
            _ => true,
        });
        return
        [
            .. kept.Select(l => l.Kind == SimProfileLineKind.Hero ? l.WithText($"{l.Key}=\"{Name}\"") : l),
            .. Own.Select(l => l.Kind == SimProfileLineKind.Character ? l.Assigning() : l),
        ];
    }

    public IEnumerable<SimProfileFileLine> OwnWithNewActions()
    {
        var started = new HashSet<string>();
        return Own.Select(l => l.Kind == SimProfileLineKind.Action && started.Add(l.Key) ? l.Assigning() : l);
    }
}
