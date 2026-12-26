using System.Text.RegularExpressions;
using FellowshipSim.Core;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Simc;

public sealed partial record SimcFile(string? Hero, string? ProfileHero, int HeroLine, string ActionList, string Profile, IReadOnlySet<int> ProfileLines, IReadOnlyList<SimcSection> Sections)
{
    [GeneratedRegex(@"^[A-Za-z0-9_.]+\s*\+?=")]
    private static partial Regex KeyedLine();

    public static SimcFile Of(string? path, string text)
    {
        var lines = text.Split('\n');
        var heroLine = Array.FindIndex(lines, SimProfile.IsCharacterLine);
        var profileHero = heroLine >= 0 ? SimcProfile.HeroOf(SimProfile.KeyOf(lines[heroLine].Trim())) : null;

        var actionList = text.ToCharArray();
        var profile = text.ToCharArray();
        var profileLines = new HashSet<int>();
        var lineStart = 0;
        for (var n = 0; n < lines.Length; lineStart += lines[n].Length + 1, n++)
        {
            var line = lines[n].Trim();
            var isProfileLine = line.Length > 0 && !line.StartsWith('#') && !SimcProfile.IsActionLine(line)
                && (profileHero != null || KeyedLine().IsMatch(line) || SimProfile.IsOverrideLine(line));
            if (isProfileLine) profileLines.Add(n);
            Array.Fill(isProfileLine ? actionList : profile, ' ', lineStart, lines[n].TrimEnd('\r').Length);
        }
        var hero = profileHero ?? HeroOfFolder(path);
        var actions = new string(actionList);
        return new SimcFile(hero != null && Catalog.HasHero(hero) ? hero : null, profileHero, heroLine, actions, new string(profile), profileLines, SimcSection.Of(text, actions));
    }

    public SimcSection SectionAt(int line) => Sections.FirstOrDefault(s => s.HasLine(line)) ?? Sections[^1];

    private static string? HeroOfFolder(string? path)
    {
        for (var folder = path == null ? null : new FileInfo(path).Directory; folder != null; folder = folder.Parent)
        {
            if (BuildHeroes.Find(folder.Name) is { } hero) return hero;
        }
        return null;
    }
}
