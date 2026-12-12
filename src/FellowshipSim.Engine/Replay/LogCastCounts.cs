namespace FellowshipSim.Engine.Replay;

internal sealed class LogCastCounts
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);

    public LogCastCounts(IEnumerable<ReplayCommand> commands)
    {
        foreach (var cast in commands.Where(c => c.Kind is CommandKind.Cast or CommandKind.CompleteCast))
        {
            _counts[cast.AbilityName] = _counts.GetValueOrDefault(cast.AbilityName) + 1;
        }
    }

    public void CopyTo(Dictionary<string, int> counts)
    {
        foreach (var (name, count) in _counts) counts[name] = count;
    }
}
