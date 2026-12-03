namespace FellowshipSim.Core.Domain;

public static class DpsMemberDamageTaken
{
    public const double ArdeosMitigation = 0.7220;

    public const double ArdeosSustain = 0.8424;

    public const double ElarionMitigation = 0.6069;

    public const double ElarionSustain = 0.8835;

    public const double GundeMitigation = 0.7143;

    public const double GundeSustain = 0.8769;

    public const double MaraMitigation = 0.6225;

    public const double MaraSustain = 0.8608;

    public const double RimeMitigation = 0.6034;

    public const double RimeSustain = 0.8470;

    public const double TariqMitigation = 0.5433;

    public const double TariqSustain = 0.8923;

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
