namespace FellowshipSim.Core.APL;

public static class AplNames
{
    public static string Slug(string name) => Slugs.GetOrAdd(name, n =>
        new string(n.ToLowerInvariant().Replace(' ', '_').Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray()));

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Slugs = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Keys = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Hero, Dictionary<string, Ability?>> Found = new();

    public static bool NamesAbility(string aplName, Ability ability)
    {
        var key = Key(aplName);
        return Key(ability.Name) == key || Key(ability.GetType().Name) == key;
    }

    public static Ability? FindAbility(Hero hero, string aplName)
    {
        var found = Found.GetValue(hero, _ => new Dictionary<string, Ability?>());
        if (!found.TryGetValue(aplName, out var ability))
        {
            ability = hero.Abilities.FirstOrDefault(a => NamesAbility(aplName, a));
            found[aplName] = ability;
        }
        return ability;
    }

    public static bool SameName(string first, string second) => Key(first) == Key(second);

    private static string Key(string name) => Keys.GetOrAdd(name, n => Slug(n).Replace("_", ""));
}
