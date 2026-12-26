using System.Text;

namespace FellowshipSim.Engine;

public sealed class SimProfileFile
{
    public const string CopyAboveHeroProblem = "a copy goes below the profile it copies";

    private readonly IReadOnlyList<SimProfileSection> _sections;
    private readonly IReadOnlyList<SimProfileFileLine> _leftOutOfProfile;

    private SimProfileFile(IReadOnlyList<SimProfileText> profiles, IReadOnlyList<SimProfileSection> sections, IReadOnlyList<SimProfileFileLine> leftOutOfProfile, IReadOnlyList<SimProfileProblem> found)
    {
        Profiles = profiles;
        _sections = sections;
        _leftOutOfProfile = leftOutOfProfile;
        FoundProblems = found;
    }

    public IReadOnlyList<SimProfileText> Profiles { get; }

    private IReadOnlyList<SimProfileProblem> FoundProblems { get; }

    public static SimProfileFile Parse(string text)
    {
        var lines = text.Split('\n');
        if (!lines.Any(SimProfile.IsCopyLine)) return new SimProfileFile([new SimProfileText(text, [.. Enumerable.Range(1, lines.Length)])], [], [], []);
        var file = Read(text);
        if (file.FoundProblems is not [var first, ..]) return file;
        throw first.Line is { } line ? SimProfile.Error(line, lines[line - 1].Trim(), first.Problem) : new FormatException(first.Problem);
    }

    public static IReadOnlyList<SimProfileProblem> Problems(string text)
    {
        return text.Split('\n').Any(SimProfile.IsCopyLine) ? Read(text).FoundProblems : SimProfile.Problems(text);
    }

    public string Format(SimProfile profile)
    {
        if (_sections.Count == 0) return profile.Format();
        var text = new StringBuilder();
        foreach (var line in _leftOutOfProfile) text.AppendLine(line.Line.Text);
        if (_leftOutOfProfile.Count > 0) text.AppendLine();
        text.AppendLine(profile.Format().TrimEnd());
        foreach (var section in _sections.Skip(1))
        {
            text.AppendLine();
            text.AppendLine(section.Copy.Format());
            var own = section.AddsToNoActions && profile.Profile.ActionList.Length > 0 ? section.OwnWithNewActions() : section.Own;
            foreach (var written in own.SelectMany(l => l.Written)) text.AppendLine(written.Text);
        }
        return text.ToString();
    }

    private static SimProfileFile Read(string text)
    {
        var lines = text.Split('\n');
        var read = SimProfileSections.Read(text);
        if (read.Profiles.Count == 0)
        {
            var others = SimProfile.Problems(string.Join('\n', lines.Select(l => SimProfile.IsCopyLine(l) ? "" : l)));
            return new SimProfileFile([], [], [], InFileOrder(read.Problems.Concat(others)));
        }
        var checks = read.Profiles.Select(p => ProfileCheck.Of(p.Lines(), read.Shared, lines)).ToList();
        var used = checks.SelectMany(c => c.Lines.Where(l => l.Kind == SimProfileLineKind.Override && !c.HasProblem(l))).Select(l => l.Line.Number).ToHashSet();
        bool LeftOut(ProfileCheck check, SimProfileFileLine line) => used.Contains(line.Line.Number) && check.HasProblem(line);
        var problems = checks.SelectMany(c => c.Problems).Where(p => p.Line is not { } line || !used.Contains(line));
        return new SimProfileFile(
            [.. checks.Select(c => TextOf(c.Lines.Where(l => !LeftOut(c, l)), read.Shared))],
            read.Profiles,
            [.. checks[0].Lines.Where(l => LeftOut(checks[0], l))],
            InFileOrder(read.Problems.Concat(problems)));
    }

    private static IReadOnlyList<SimProfileProblem> InFileOrder(IEnumerable<SimProfileProblem> problems) =>
        [.. problems.DistinctBy(p => p.Line == null ? p : p with { Problem = "", At = null }).OrderBy(p => p.Line ?? 0)];

    private static SimProfileText TextOf(IEnumerable<SimProfileFileLine> lines, IReadOnlyList<SimProfileFileLine> shared)
    {
        var written = lines.SelectMany(l => l.Written).Append(new NumberedText(0, "")).Concat(shared.SelectMany(l => l.Written)).ToList();
        return new SimProfileText(string.Join('\n', written.Select(w => w.Text)), [.. written.Select(w => w.Number)]);
    }

    private sealed record ProfileCheck(IReadOnlyList<SimProfileFileLine> Lines, IReadOnlyList<SimProfileProblem> Problems)
    {
        public static ProfileCheck Of(IReadOnlyList<SimProfileFileLine> lines, IReadOnlyList<SimProfileFileLine> shared, string[] fileLines)
        {
            var text = TextOf(lines, shared);
            return new ProfileCheck(lines, [.. SimProfile.Problems(text.Text).Select(p => InFile(p, text, fileLines))]);
        }

        private static SimProfileProblem InFile(SimProfileProblem problem, SimProfileText text, string[] fileLines)
        {
            if (problem.Line is not { } line) return problem;
            var number = text.FileLines[line - 1];
            var inFile = problem with { Line = number };
            return number == 0 ? inFile : inFile.Indented(fileLines[number - 1]);
        }

        public bool HasProblem(SimProfileFileLine line) => Problems.Any(p => p.Line == line.Line.Number);
    }
}
