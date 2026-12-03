using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Import;

namespace FellowshipSim.UI.Build;

public sealed record StatEnchantOption(StatEnchant Enchant, string Name)
{
    public string? IconUrl => GameIcons.StatEnchants.GetValueOrDefault(Enchant.Id);

    public string StatsText => $"{StatName(Enchant.FirstRating)} + {StatName(Enchant.SecondRating)}";

    private static string StatName(FellowshipSim.Core.Engine.StatType rating) => rating.ToString().Replace("Rating", "");
}
