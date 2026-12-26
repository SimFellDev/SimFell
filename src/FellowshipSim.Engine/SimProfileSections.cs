using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

internal sealed class SimProfileSections
{
    private readonly List<NumberedText> _comments = [];
    private readonly List<SimProfileFileLine> _aboveHero = [];
    private readonly List<SimProfileSection> _profiles = [];
    private readonly List<SimProfileFileLine> _shared = [];
    private readonly List<SimProfileProblem> _problems = [];
    private SimProfileFileLine? _last;
    private bool _inParty;

    private SimProfileSections()
    {
    }

    public IReadOnlyList<SimProfileSection> Profiles => _profiles;

    public IReadOnlyList<SimProfileFileLine> Shared => _shared;

    public IReadOnlyList<SimProfileProblem> Problems => _problems;

    public static SimProfileSections Read(string text)
    {
        var lines = text.Split('\n');
        var sections = new SimProfileSections();
        for (var i = 0; i < lines.Length; i++) sections.Add(new NumberedText(i + 1, lines[i].TrimEnd('\r')));
        sections._last?.CommentsBelow.AddRange(sections._comments);
        return sections;
    }

    private void Add(NumberedText raw)
    {
        var line = raw.Text.Trim();
        if (line.Length == 0)
        {
            if (_last == null) return;
            _last.CommentsBelow.AddRange(_comments);
            _comments.Clear();
            return;
        }
        if (line.StartsWith('#'))
        {
            _comments.Add(raw);
            return;
        }
        if (SimProfile.IsCopyLine(line)) Open(raw);
        else if (KindOf(line, out var problem) is { } kind) Add(new SimProfileFileLine(kind, SimProfile.KeyOf(line), SimProfileFileLine.IsAdding(line), raw with { Text = line }, [.. _comments]));
        else if (problem != null) _problems.Add(new SimProfileProblem(raw.Number, problem));
        _comments.Clear();
    }

    private void Open(NumberedText raw)
    {
        var line = raw.Text.Trim();
        var places = CopyLine.PlacesOf(line);
        void Problem(string text, LinePlace? at) => _problems.Add(new SimProfileProblem(raw.Number, text, at).Indented(raw.Text));
        _last = null;
        _inParty = false;
        if (_profiles.Count == 0)
        {
            Problem(SimProfileFile.CopyAboveHeroProblem, places?.Name);
            return;
        }
        var above = _profiles[^1];
        CopyLine copy;
        try
        {
            copy = CopyLine.Parse(line[(line.IndexOf('=') + 1)..]);
        }
        catch (FormatException exception)
        {
            Problem(exception.Message, null);
            _profiles.Add(new SimProfileSection(above.Name, raw.Number, above, namesSource: false));
            return;
        }
        var source = copy.Source == null ? above : _profiles.FirstOrDefault(p => p.Name == copy.Source);
        if (_profiles.Any(p => p.Name == copy.Name)) Problem($"'{copy.Name}' is already a profile of this file", places?.Name);
        else if (source == null) Problem($"there is no profile '{copy.Source}' above this line", places?.Source);
        _profiles.Add(new SimProfileSection(copy.Name, raw.Number, source ?? above, source != null && source != above));
    }

    private void Add(SimProfileFileLine line)
    {
        if (line.Kind == SimProfileLineKind.Hero)
        {
            var profile = new SimProfileSection(line.Value.Trim('"').Trim(), line.Line.Number, null, namesSource: false);
            profile.Own.AddRange(_aboveHero);
            _profiles.Add(profile);
        }
        var section = line.Kind == SimProfileLineKind.Shared ? _shared : _profiles.Count == 0 ? _aboveHero : _profiles[^1].Own;
        section.Add(line);
        if (line.Kind is SimProfileLineKind.Hero or SimProfileLineKind.Character or SimProfileLineKind.Action || SimProfile.IsDungeonLine(line.Line.Text)) _last = line;
    }

    private SimProfileLineKind? KindOf(string line, out string? problem)
    {
        problem = null;
        var key = SimProfile.KeyOf(line);
        if (SimProfile.IsPartyLine(line)) _inParty = true;
        if (_inParty && PartyMemberLine.Keys.Contains(key)) return SimProfileLineKind.Shared;
        if (PartyMemberLine.MemberOnlyKeys.Contains(key)) problem = SimProfile.MemberKeyProblem;
        else if (SimcProfile.IsActionLine(line)) return SimProfileLineKind.Action;
        else if (SimProfile.IsOverrideLine(line)) return SimProfileLineKind.Override;
        else if (!SimProfile.IsCharacterLine(line)) return SimProfileLineKind.Shared;
        else if (_inParty) problem = SimProfile.HeroLineAfterPartyProblem;
        else if (_profiles.Count == 0) return SimProfileLineKind.Hero;
        else if (SimcProfile.HeroOf(key) != null)
        {
            if (SimcProfile.HeroOf(_profiles[0].Own.First(l => l.Kind == SimProfileLineKind.Hero).Key) != null) problem = SimProfile.SecondHeroLineProblem;
        }
        else if (_profiles.Count > 1 && SimProfileFileLine.IsAdding(line) && SimcProfile.SingleValueKeys.Contains(key)) problem = $"{key} has one value, and {key}=<value> replaces it";
        else return SimProfileLineKind.Character;
        return null;
    }
}
