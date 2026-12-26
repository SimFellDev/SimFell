using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Xavian;

namespace FellowshipSim.Engine.Ranking;

public sealed record MeasuredFights(string Hero, RankFocus Focus, IReadOnlyList<double> DeviationPercents)
{
    private static readonly IReadOnlyList<double> DeviationSeconds = [30, 60, 120, 180, 300, 600];

    private static readonly IReadOnlyList<MeasuredFights> RimeFights = Undamaged(Rime.HeroName, [11.0, 9.5, 6.9, 6.0, 4.8, 3.3]);

    private static readonly IReadOnlyList<MeasuredFights> HelenaFights = Damaged(Helena.HeroName, RankMeasure.Ehrps,
        dps: [8.6, 6.8, 9.4, 6.1, 4.3, 2.8],
        survival: [54.7, 41.0, 32.5, 27.5, 22.1, 16.5],
        balance: [12.7, 10.7, 9.4, 7.2, 5.3, 3.7]);

    private static readonly IReadOnlyList<MeasuredFights> SylvieFights = Damaged(Sylvie.HeroName, RankMeasure.Hps,
        dps: [19.5, 15.9, 15.3, 10.5, 8.0, 5.5],
        survival: [27.5, 20.1, 15.7, 13.8, 11.6, 8.8],
        balance: [16.4, 12.6, 12.8, 10.2, 8.0, 5.9]);

    public static IReadOnlyList<MeasuredFights> All { get; } =
    [
        .. RimeFights,
        .. Undamaged(Ardeos.HeroName, [10.5, 9.7, 7.9, 6.6, 4.9, 3.6]),
        .. Undamaged(Elarion.HeroName, [12.8, 9.4, 9.5, 8.8, 7.4, 4.5]),
        .. Undamaged(Gunde.HeroName, [13.6, 10.3, 7.8, 9.0, 5.8, 3.9]),
        .. Undamaged(Mara.HeroName, [12.7, 9.8, 11.8, 7.9, 7.6, 4.1]),
        .. Undamaged(Tariq.HeroName, [12.6, 10.2, 11.0, 7.7, 7.0, 4.2]),
        .. HelenaFights,
        .. Damaged(Meiko.HeroName, RankMeasure.Ehrps,
            dps: [6.6, 5.0, 4.0, 8.5, 5.0, 2.5],
            survival: [65.1, 49.4, 37.8, 33.8, 27.1, 19.5],
            balance: [16.1, 12.5, 9.5, 9.3, 6.8, 4.6]),
        .. Damaged(Xavian.HeroName, RankMeasure.Ehrps,
            dps: [9.9, 9.0, 11.0, 9.1, 7.1, 5.1],
            survival: [121.5, 93.3, 74.4, 63.9, 52.1, 38.1],
            balance: [9.8, 8.7, 7.7, 6.2, 4.6, 3.3]),
        .. Undamaged(Helena.HeroName, [8.3, 6.6, 8.8, 5.5, 4.0, 2.7]),
        .. Undamaged(Meiko.HeroName, [6.8, 5.1, 4.3, 8.8, 5.1, 2.6]),
        .. Undamaged(Xavian.HeroName, [9.7, 8.1, 6.4, 5.5, 4.5, 3.4]),
        .. SylvieFights,
        .. Damaged(Aeona.HeroName, RankMeasure.Hps,
            dps: [15.5, 13.4, 10.1, 8.7, 6.6, 4.7],
            survival: [22.2, 15.6, 11.6, 9.9, 8.3, 6.4],
            balance: [12.5, 9.6, 6.9, 5.9, 4.6, 3.4]),
        .. Damaged(Vigour.HeroName, RankMeasure.Hps,
            dps: [18.3, 13.6, 10.0, 10.7, 9.0, 7.8],
            survival: [28.0, 21.1, 15.9, 13.5, 11.2, 8.8],
            balance: [15.7, 11.9, 9.0, 8.8, 7.5, 6.5]),
        .. Undamaged(Sylvie.HeroName, [17.4, 13.3, 9.8, 8.2, 6.3, 4.6]),
        .. Undamaged(Aeona.HeroName, [8.1, 6.3, 4.4, 3.7, 2.9, 2.4]),
        .. Undamaged(Vigour.HeroName, [15.6, 11.8, 8.2, 6.8, 5.2, 3.7]),
    ];

    private static IReadOnlyList<MeasuredFights> Undamaged(string hero, IReadOnlyList<double> dps) => [new(hero, new(RankMeasure.Dps), dps)];

    private static IReadOnlyList<MeasuredFights> Damaged(string hero, RankMeasure measure, IReadOnlyList<double> dps, IReadOnlyList<double> survival, IReadOnlyList<double> balance) =>
    [
        new(hero, new(RankMeasure.Dps, measure), dps),
        new(hero, new(measure, measure), survival),
        new(hero, new(RankMeasure.Balance, measure), balance),
    ];

    public double DeviationPercentAt(double seconds)
    {
        if (seconds <= DeviationSeconds[0]) return DeviationPercents[0];
        for (var i = 1; i < DeviationSeconds.Count; i++)
        {
            if (seconds > DeviationSeconds[i]) continue;
            var share = (seconds - DeviationSeconds[i - 1]) / (DeviationSeconds[i] - DeviationSeconds[i - 1]);
            return double.Lerp(DeviationPercents[i - 1], DeviationPercents[i], share);
        }
        return DeviationPercents[^1];
    }

    private static MeasuredFights ReferenceOf(RankFocus focus) => (focus.Survival switch
    {
        RankMeasure.Ehrps => HelenaFights,
        RankMeasure.Hps => SylvieFights,
        _ => RimeFights,
    }).Single(f => f.Focus == focus);

    public static MeasuredFights Of(string hero, RankFocus focus) =>
        All.FirstOrDefault(f => f.Focus == focus && f.Hero.Equals(hero, StringComparison.OrdinalIgnoreCase)) ?? ReferenceOf(focus);
}
