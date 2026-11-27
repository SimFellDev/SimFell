namespace FellowshipSim.Core.Domain;

/// <summary>
/// The share of the damage-taken formula's damage a DPS member other than the hero takes in a sim of a hero with role
/// <see cref="Role.Healer"/>: its hero's own mitigation and own healing, which the member does not cast. Measured over the DPS
/// players of the whole-fight files of data/fights (HealerDeathMeasureTests.A_Dps_Players_Own_Mitigation_And_Healing,
/// data/research/tank-healer/healer-sim-deaths/dps-self.txt):
/// <list type="bullet">
/// <item>Mitigation: over the enemies' hits on the player outside every aura the sim puts on a member from its own source,
/// the damage before the absorbs (the health loss amount −
/// min(absorbed, amount) of WP20, plus absorbed) over the formula's: the unmitigated amount × ArmorMultiplier of the player's
/// combatantinfo Armor for a hit whose creature slot's preset has the Armor flag, else the unmitigated amount. A hit of no
/// creature slot is left out. The auras left out are Storm Shield (1002700), Martial Command (1001240), Grand Melee
/// (1002205), and each aura with a damage taken modifier of the replay's party buffs and of the healer heroes' and the
/// legendaries' classes (the list is in dps-self.txt). The per-fight spread is wide: Elarion 0.60 to 0.87.</item>
/// <item>Own healing: the player's heals and absorbs on itself over the damage before the absorbs of all its hits. A member's
/// own heal lands on its own damage, so it counts as damage it does not take.</item>
/// </list>
/// The member's share is Mitigation × (1 − Own healing).
/// </summary>
public static class DpsMemberDamageTaken
{
    /// <summary>Ardeos: 13.27 M over 19.86 M in 20 players' fights. D1fBhVPkwYKXWbpr fight 1 0.819, Hzc78X3TFPvMVnhb fight 3 0.615.</summary>
    public const double ArdeosMitigation = 0.6679;

    /// <summary>Ardeos: 0.81 M heals and 4.86 M absorbs over 38.78 M. D1fBhVPkwYKXWbpr fight 1 0.129, Hzc78X3TFPvMVnhb fight 3 0.134.</summary>
    public const double ArdeosOwnHealing = 0.1461;

    /// <summary>Elarion: 19.07 M over 26.85 M in 25 players' fights. xkGbdm8aNDwTcgjF fight 17 0.818, Prvc4XmbdHBaVRKy fight 12 0.871, 7Zmfx9gq6HjvThzc fight 2 0.598.</summary>
    public const double ElarionMitigation = 0.7101;

    /// <summary>Elarion: 1.66 M heals and 3.49 M absorbs over 48.70 M. xkGbdm8aNDwTcgjF fight 17 0.064, Prvc4XmbdHBaVRKy fight 12 0.151.</summary>
    public const double ElarionOwnHealing = 0.1058;

    /// <summary>Gunde: 9.72 M over 14.55 M in 12 players' fights. Hzc78X3TFPvMVnhb fight 3 0.578, PFtrX9RZJxmv1QfT fight 2 0.552.</summary>
    public const double GundeMitigation = 0.6684;

    /// <summary>Gunde: 0.52 M heals and 2.36 M absorbs over 20.94 M. Hzc78X3TFPvMVnhb fight 3 0.069, PFtrX9RZJxmv1QfT fight 2 0.137.</summary>
    public const double GundeOwnHealing = 0.1375;

    /// <summary>Mara: 19.90 M over 27.72 M in 22 players' fights. xkGbdm8aNDwTcgjF fight 17 0.733, WcTBrQNX46m9axqP fight 12 0.593.</summary>
    public const double MaraMitigation = 0.7176;

    /// <summary>Mara: 0.96 M heals and 4.68 M absorbs over 46.09 M. xkGbdm8aNDwTcgjF fight 17 0.052, WcTBrQNX46m9axqP fight 12 0.236.</summary>
    public const double MaraOwnHealing = 0.1225;

    /// <summary>Rime: 8.31 M over 11.74 M in 17 players' fights. D1fBhVPkwYKXWbpr fight 1 0.828, WcTBrQNX46m9axqP fight 12 0.550.</summary>
    public const double RimeMitigation = 0.7079;

    /// <summary>Rime: 1.76 M heals and 2.66 M absorbs over 26.88 M. D1fBhVPkwYKXWbpr fight 1 0.232, WcTBrQNX46m9axqP fight 12 0.330.</summary>
    public const double RimeOwnHealing = 0.1643;

    /// <summary>Tariq: 6.84 M over 9.80 M in 16 players' fights. 7Zmfx9gq6HjvThzc fight 2 0.647, the others in dps-self.txt.</summary>
    public const double TariqMitigation = 0.6977;

    /// <summary>Tariq: 0.47 M heals and 1.94 M absorbs over 26.49 M. 7Zmfx9gq6HjvThzc fight 2 0.067.</summary>
    public const double TariqOwnHealing = 0.0909;

    /// <summary>The member's share of a mitigation and an own healing share: mitigation × (1 − own healing).</summary>
    public static double Share(double mitigation, double ownHealing) => mitigation * (1 - ownHealing);

    /// <summary>The share of a DPS member of hero <paramref name="hero"/> (a hero record's name, any case); 1 for a hero with none.</summary>
    public static double For(string hero) => hero.ToLowerInvariant() switch
    {
        "ardeos" => Share(ArdeosMitigation, ArdeosOwnHealing),
        "elarion" => Share(ElarionMitigation, ElarionOwnHealing),
        "gunde" => Share(GundeMitigation, GundeOwnHealing),
        "mara" => Share(MaraMitigation, MaraOwnHealing),
        "rime" => Share(RimeMitigation, RimeOwnHealing),
        "tariq" => Share(TariqMitigation, TariqOwnHealing),
        _ => 1.0,
    };
}
