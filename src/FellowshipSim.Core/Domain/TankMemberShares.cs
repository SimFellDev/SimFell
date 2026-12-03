namespace FellowshipSim.Core.Domain;

public static class TankMemberShares
{
    public static readonly DamageTakenShares Helena = new(0.1006, 0.1405, 0.3328);

    public const double HelenaSustain = 0.6245;

    public static readonly DamageTakenShares Meiko = new(0.0766, 0.1534, 0.2376);

    public const double MeikoSustain = 0.7611;

    public static readonly DamageTakenShares Xavian = new(0.0702, 0.1942, 0.2711);

    public const double XavianSustain = 0.4279;

    public static DamageTakenShares? For(string hero) => hero.ToLowerInvariant() switch
    {
        "helena" => Helena,
        "meiko" => Meiko,
        "xavian" => Xavian,
        _ => null,
    };

    public static double SustainFor(string hero) => hero.ToLowerInvariant() switch
    {
        "helena" => HelenaSustain,
        "meiko" => MeikoSustain,
        "xavian" => XavianSustain,
        _ => 1.0,
    };
}
