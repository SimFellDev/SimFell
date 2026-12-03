using System.Text;

namespace FellowshipSim.Codex.Generators;

internal static class CreatureClassNames
{
    public static Dictionary<int, string> Of(IEnumerable<(int Id, string Name)> creatures)
    {
        var all = creatures.ToList();
        var shared = new HashSet<string>(all.GroupBy(c => PascalCase(c.Name)).Where(g => g.Count() > 1).Select(g => g.Key), StringComparer.Ordinal);
        var names = new Dictionary<int, string>();
        foreach (var (id, creatureName) in all)
        {
            string name = PascalCase(creatureName);
            if (name.Length == 0 || shared.Contains(name) || !char.IsLetter(name[0])) name = $"{(name.Length == 0 ? "Creature" : name)}{id}";
            names[id] = $"{name}GameCreature";
        }
        return names;
    }

    public static string PascalCase(string name)
    {
        var result = new StringBuilder();
        bool start = true;
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c))
            {
                result.Append(start ? char.ToUpperInvariant(c) : c);
                start = false;
            }
            else if (c != '\'') start = true;
        }
        return result.ToString();
    }
}
