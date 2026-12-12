using System.Text;

namespace FellowshipSim.Core.Dungeons.Affixes;

public abstract class DungeonAffix
{
    public abstract int Id { get; }

    public abstract string Name { get; }

    public abstract string? Icon { get; }

    public abstract string Description { get; }

    public string Key => KeyOf(Name);

    internal abstract void Begin(AffixRun run);

    public virtual void ApplyToHero(Hero hero) { }

    public static IReadOnlyList<DungeonAffix> All => Catalog.DungeonAffixes;

    public static DungeonAffix? ByKey(string key) => All.FirstOrDefault(a => a.Key == key);

    public static DungeonAffix? ById(int id) => All.FirstOrDefault(a => a.Id == id);

    private static string KeyOf(string name)
    {
        var key = new StringBuilder();
        foreach (var character in name)
        {
            if (char.IsLetterOrDigit(character)) key.Append(char.ToLowerInvariant(character));
            else if (character != '\'' && key.Length > 0 && key[^1] != '_') key.Append('_');
        }
        return key.ToString().TrimEnd('_');
    }
}
