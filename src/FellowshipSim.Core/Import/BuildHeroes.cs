namespace FellowshipSim.Core.Import;

public static class BuildHeroes
{
    public static IReadOnlyList<string> Names { get; } = Catalog.Heroes.Keys.Concat(GameHeroData.MainStats.Keys)
        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();

    public static string? Find(string name) => Names.FirstOrDefault(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsBuildOnly(string hero) => !Catalog.HasHero(hero) && GameHeroData.MainStats.ContainsKey(hero);

    public static Hero Create(string hero) => IsBuildOnly(hero)
        ? new BuildOnlyHero(GameHeroData.ByName(hero)!, GameHeroData.TalentTrees[hero], GameHeroData.MainStats[hero], GameHeroData.Weapons[hero])
        : Catalog.CreateHero(hero);

    public static string? TalentName(string hero, int id) =>
        Catalog.CreateTalent(id)?.Name ?? (IsBuildOnly(hero) ? GameHeroData.TalentNames.GetValueOrDefault(id) : null);

    public static string? LegendaryName(string hero, int itemId) =>
        Catalog.CreateLegendary(hero, itemId)?.Name ?? GameHeroData.Legendaries.GetValueOrDefault(hero)?.GetValueOrDefault(itemId);
}
