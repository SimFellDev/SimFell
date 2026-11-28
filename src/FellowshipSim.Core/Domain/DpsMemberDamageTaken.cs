namespace FellowshipSim.Core.Domain;

/// <summary>
/// A DPS member's terms in a sim of a hero with role <see cref="Role.Healer"/>, by the member's hero, over the 41 whole-fight
/// files of patch 0.5.1.0 with a healer (PartyTermMeasureTests, data/research/tank-healer/pattern-model/party-terms.txt), the
/// healer as the simulated player:
/// <list type="bullet">
/// <item>Mitigation: over the landed enemy hits on the player outside the auras the sim's healer, tank member and party buffs
/// put on a member (FellowshipSim.Engine's MemberDamageTakenAuras), level 2 over the damage-taken formula's amount: the
/// <c>unmitigatedAmount</c> × ArmorMultiplier of the player's <c>combatantinfo</c> Armor for a hit whose preset has the Armor
/// flag. Level 2 is the health lost plus <c>absorbed</c> (0 health lost with an absorb pool left after the hit, else
/// max(<c>amount</c> − <c>absorbed</c>, 0); data/research/tank-healer/absorb-driver/answer.md). The sim rolls the member's
/// miss, dodge and parry itself.</item>
/// <item>Sustain: level 3 over level 2 of every hit, level 3 being level 2 less the heals and absorbs on the player of every
/// player but the healer (its own, the tank's and the other DPS players').</item>
/// </list>
/// </summary>
public static class DpsMemberDamageTaken
{
    /// <summary>Ardeos: 17.12 M over 23.70 M, 15 players.</summary>
    public const double ArdeosMitigation = 0.7220;

    /// <summary>Ardeos: 24.13 M over 28.64 M; per file median 0.833, 0.692 to 0.891.</summary>
    public const double ArdeosSustain = 0.8424;

    /// <summary>Elarion: 13.70 M over 22.57 M, 19 players.</summary>
    public const double ElarionMitigation = 0.6069;

    /// <summary>Elarion: 28.32 M over 32.06 M; per file median 0.888, 0.742 to 0.945.</summary>
    public const double ElarionSustain = 0.8835;

    /// <summary>Gunde: 7.77 M over 10.87 M, 7 players.</summary>
    public const double GundeMitigation = 0.7143;

    /// <summary>Gunde: 11.74 M over 13.39 M; per file median 0.887, 0.813 to 0.932.</summary>
    public const double GundeSustain = 0.8769;

    /// <summary>Mara: 15.56 M over 25.00 M, 16 players.</summary>
    public const double MaraMitigation = 0.6225;

    /// <summary>Mara: 25.31 M over 29.40 M; per file median 0.856, 0.770 to 0.908.</summary>
    public const double MaraSustain = 0.8608;

    /// <summary>Rime: 11.77 M over 19.51 M, 14 players.</summary>
    public const double RimeMitigation = 0.6034;

    /// <summary>Rime: 21.70 M over 25.62 M; per file median 0.852, 0.783 to 0.873.</summary>
    public const double RimeSustain = 0.8470;

    /// <summary>Tariq: 7.79 M over 14.33 M, 11 players.</summary>
    public const double TariqMitigation = 0.5433;

    /// <summary>Tariq: 17.05 M over 19.11 M; per file median 0.916, 0.765 to 0.958.</summary>
    public const double TariqSustain = 0.8923;

    /// <summary>The mitigation of a DPS member of hero <paramref name="hero"/> (a hero record's name, any case); 1 for a hero with none.</summary>
    public static double For(string hero) => hero.ToLowerInvariant() switch
    {
        "ardeos" => ArdeosMitigation,
        "elarion" => ElarionMitigation,
        "gunde" => GundeMitigation,
        "mara" => MaraMitigation,
        "rime" => RimeMitigation,
        "tariq" => TariqMitigation,
        _ => 1.0,
    };

    /// <summary>The sustain share of a DPS member of hero <paramref name="hero"/>; 1 for a hero with none.</summary>
    public static double SustainFor(string hero) => hero.ToLowerInvariant() switch
    {
        "ardeos" => ArdeosSustain,
        "elarion" => ElarionSustain,
        "gunde" => GundeSustain,
        "mara" => MaraSustain,
        "rime" => RimeSustain,
        "tariq" => TariqSustain,
        _ => 1.0,
    };
}
