using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class RatingValues(IReadOnlyDictionary<Modifier, double> values)
{
    private readonly IReadOnlyDictionary<StatType, double> _values = Solve(values);

    public double Of(GearStats stats) =>
        stats.Crit * _values[StatType.CritRating] + stats.Expertise * _values[StatType.ExpertiseRating]
        + stats.Haste * _values[StatType.HasteRating] + stats.Spirit * _values[StatType.SpiritRating];

    private static IReadOnlyDictionary<StatType, double> Solve(IReadOnlyDictionary<Modifier, double> values)
    {
        double ValueOf(StatEnchant enchant) => values.GetValueOrDefault(new Modifier(ModifierKind.StatEnchant, enchant.Id));
        var ratings = StatEnchant.All.SelectMany(e => new[] { e.FirstRating, e.SecondRating }).Distinct().ToList();
        var othersOfARating = ratings.Count - 1;
        var everyRating = StatEnchant.All.Sum(ValueOf) / othersOfARating;
        return ratings.ToDictionary(r => r, r =>
            (StatEnchant.All.Where(e => e.FirstRating == r || e.SecondRating == r).Sum(ValueOf) - everyRating)
            / (othersOfARating - 1) / StatEnchant.RatingPerEnchant);
    }
}
