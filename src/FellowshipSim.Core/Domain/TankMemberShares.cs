namespace FellowshipSim.Core.Domain;

/// <summary>
/// Each tank hero's <see cref="DamageTakenShares"/> and sustain share, over the 41 whole-fight files of patch 0.5.1.0 with a
/// healer (PartyTermMeasureTests, data/research/tank-healer/pattern-model/party-terms.txt), the healer as the simulated player.
/// <list type="bullet">
/// <item>A share is the tank player's level 2 over its level 1 by the <see cref="DamageTakenClass"/> of each hit, over the
/// hits outside the auras the sim's healer and party buffs put on a member (FellowshipSim.Engine's MemberDamageTakenAuras). Level 1
/// is the hit's <c>unmitigatedAmount</c>; a miss, dodge or parry has none and counts the mean of its ability's landed hits
/// on the tank in its file, as the pattern reader counts it, and 0 in level 2, so the share holds the tank's avoidance. Level
/// 2 is the health lost plus <c>absorbed</c>: 0 health lost with an absorb pool left after the hit, else
/// max(<c>amount</c> − <c>absorbed</c>, 0) (data/research/tank-healer/absorb-driver/answer.md).</item>
/// <item>The sustain share is level 3 over level 2 of every hit: level 2 less the heals and the absorbs on the tank of every
/// player but the healer, the tank's own among them. Per file it varies less than the same heals and absorbs a second
/// (coefficients of variation below), so the sim takes it as a share of each hit.</item>
/// </list>
/// A hit's class is its creature ability's preset (<see cref="DamageTakenShares.ClassOf"/>); an ability of no creature takes
/// the log's rule of the pattern reader.
/// </summary>
public static class TankMemberShares
{
    /// <summary>Helena: 16 players; level 1 512.9 M, 72.0 M and 31.9 M by class outside the auras.</summary>
    public static readonly DamageTakenShares Helena = new(0.1006, 0.1405, 0.3328);

    /// <summary>Helena: 84.71 M over 135.65 M; per file median 0.626, 0.524 to 0.703, coefficient of variation 0.099 (a second 0.346).</summary>
    public const double HelenaSustain = 0.6245;

    /// <summary>Meiko: 19 players; level 1 361.4 M, 45.8 M and 38.6 M by class outside the auras.</summary>
    public static readonly DamageTakenShares Meiko = new(0.0766, 0.1534, 0.2376);

    /// <summary>Meiko: 82.02 M over 107.77 M; per file median 0.771, 0.457 to 0.888, coefficient of variation 0.155 (a second 0.322).</summary>
    public const double MeikoSustain = 0.7611;

    /// <summary>Xavian: 6 players; level 1 230.0 M, 37.6 M and 22.1 M by class outside the auras.</summary>
    public static readonly DamageTakenShares Xavian = new(0.0702, 0.1942, 0.2711);

    /// <summary>Xavian: 20.50 M over 47.91 M; per file median 0.437, 0.297 to 0.548, coefficient of variation 0.213 (a second 0.261).</summary>
    public const double XavianSustain = 0.4279;

    /// <summary>The shares of tank hero <paramref name="hero"/> (a hero record's name, any case); null for a hero with none.</summary>
    public static DamageTakenShares? For(string hero) => hero.ToLowerInvariant() switch
    {
        "helena" => Helena,
        "meiko" => Meiko,
        "xavian" => Xavian,
        _ => null,
    };

    /// <summary>The sustain share of tank hero <paramref name="hero"/>; 1 for a hero with none.</summary>
    public static double SustainFor(string hero) => hero.ToLowerInvariant() switch
    {
        "helena" => HelenaSustain,
        "meiko" => MeikoSustain,
        "xavian" => XavianSustain,
        _ => 1.0,
    };
}
