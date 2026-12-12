using System.Text;

namespace FellowshipSim.Codex.Generators;

internal static class CreatureClassNames
{
    public static Dictionary<int, string> Of(IEnumerable<NamedCreature> creatures)
    {
        var all = creatures.ToList();
        var shared = new HashSet<string>(all.GroupBy(c => PascalCase(c.Name)).Where(g => g.Count() > 1).Select(g => g.Key), StringComparer.Ordinal);
        var names = new Dictionary<int, string>();
        foreach (var (id, creatureName) in all)
        {
            var name = PascalCase(creatureName);
            if (name.Length == 0 || shared.Contains(name) || !char.IsLetter(name[0])) name = $"{(name.Length == 0 ? "Creature" : name)}{id}";
            names[id] = $"{name}GameCreature";
        }
        return names;
    }

    public static string PascalCase(string name)
    {
        var result = new StringBuilder();
        var start = true;
        foreach (var character in name)
        {
            if (char.IsLetterOrDigit(character))
            {
                result.Append(start ? char.ToUpperInvariant(character) : character);
                start = false;
            }
            else if (character != '\'') start = true;
        }
        return result.ToString();
    }
}
