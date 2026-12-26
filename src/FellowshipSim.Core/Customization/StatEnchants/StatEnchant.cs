using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Customization.StatEnchants;

public sealed record StatEnchant(int Id, string StrengthName, string AgilityName, string IntellectName, StatType FirstRating, StatType SecondRating)
{
    public const int MaxRankPerItem = 300;

    public const int RatingPerEnchant = 6;

    public static IReadOnlyList<StatEnchant> All { get; } =
    [
        new(65, "Jotunn's Might", "Wyvern's Guile", "Chimera's Cunning", StatType.CritRating, StatType.ExpertiseRating),
        new(66, "Griffin's Might", "Strix's Guile", "Salamander's Cunning", StatType.CritRating, StatType.HasteRating),
        new(67, "Revenant's Might", "Wraith's Guile", "Banshee's Cunning", StatType.CritRating, StatType.SpiritRating),
        new(68, "Behemoth's Might", "Huldra's Guile", "Undine's Cunning", StatType.ExpertiseRating, StatType.HasteRating),
        new(69, "Ogre's Might", "Vampire's Guile", "Sphinx's Cunning", StatType.ExpertiseRating, StatType.SpiritRating),
        new(70, "Valkyrie's Might", "Centaur's Guile", "Unicorn's Cunning", StatType.HasteRating, StatType.SpiritRating),
    ];

    public static StatEnchant? Find(int id) => All.FirstOrDefault(e => e.Id == id);

    public string NameFor(MainStat mainStat) => mainStat switch
    {
        MainStat.Strength => StrengthName,
        MainStat.Agility => AgilityName,
        _ => IntellectName,
    };

    public string Key => $"{KeyOf(FirstRating)}_{KeyOf(SecondRating)}";

    private static string KeyOf(StatType rating) => rating.ToString().Replace("Rating", "").ToLowerInvariant();
}
