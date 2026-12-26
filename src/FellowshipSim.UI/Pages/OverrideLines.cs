using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Pages;

public sealed class OverrideLines
{
    private IReadOnlyList<EngineOverride> _entries = [];
    private ProfileLinesEdit? _unread;

    public IReadOnlyList<EngineOverride> Entries
    {
        get => _entries;
        set
        {
            _entries = EngineOverrides.Of(value).Entries;
            _unread = null;
        }
    }

    public string? UnreadText => _unread?.Text;

    public string Text => UnreadText ?? string.Join('\n', _entries.Select(EngineOverrideLine.Format));

    public string? Problem => _unread is not { } edit ? null : edit.Problems is [var first, ..] ? first.Problem : EngineOverrideLine.KeyProblem;

    public void Read(ProfileLinesEdit edit)
    {
        if (EntriesOf(edit.Text) is { } read) Entries = read;
        else _unread = edit;
    }

    public void DropUnread() => _unread = null;

    private static List<EngineOverride>? EntriesOf(string text)
    {
        var read = new List<EngineOverride>();
        foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(l => !l.StartsWith('#')))
        {
            if (EngineOverrideLine.Read(line, out _) is not { } entry) return null;
            read.Add(entry);
        }
        return read;
    }
}
