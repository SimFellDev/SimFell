namespace FellowshipSim.Core.Domain;

/// <summary>
/// Each tank hero's <see cref="DamageTakenShares"/>, from the whole-fight files of data/fights (<c>tools/measure-tank-shares.cs</c>).
/// A share is the tank player's net damage over the enemies' hits' <c>unmitigatedAmount</c>, by the
/// <see cref="DamageTakenClass"/> of each hit's ability: (<c>amount</c> + the amount other players' absorbs took − its own
/// heals' <c>amount</c> − its absorb restores) / <c>unmitigatedAmount</c>.
/// <list type="bullet">
/// <item>The absorb restore of a hit is min(<c>absorbed</c>, <c>amount</c>). The log's health falls by the hit's
/// <c>amount</c> at its damage event and rises by min(<c>absorbed</c>, <c>amount</c>) at the next event with no heal event,
/// so a hit takes max(<c>amount</c> − <c>absorbed</c>, 0) of health. These rises are the tank's health coming back with no
/// heal event: 1,244,915 against restores of 1,254,326 for Xavian (1cAfr4DvZKzMqV76 fight 10, player 107), 1,434,067
/// against 1,434,340 for Helena (D1fBhVPkwYKXWbpr fight 1, player 2), 1,321,377 against 1,335,026 for Meiko
/// (7Zmfx9gq6HjvThzc fight 1, player 3). Binary: the record's <c>amount</c> is the health loss plus the part the shields
/// absorbed less the shield pool left after the hit (record builder 0x145297702 to 0x14529773B), its <c>hitPoints</c> is
/// the health before the hit less that <c>amount</c> (0x14529773E), and health falls once, by the loss (0x1450C4E2C). The
/// restores count with the own heals.</item>
/// <item>A miss, dodge or parry has no <c>unmitigatedAmount</c> in the log, and the sim's tank member avoids no hit: each
/// one counts the mean <c>unmitigatedAmount</c> of its ability's landed hits on the tank in its file (37,635 of them; one
/// with no landed hit of its ability is left out). In 1cAfr4DvZKzMqV76 fight 10, Attack 2196 lands 161 hits on Xavian and
/// has 149 parries (hitType 8), 27 dodges (7) and 27 misses (0), none with an <c>unmitigatedAmount</c>.</item>
/// <item>The own heals and the restores divide over the three classes by each class's part of <c>amount</c> + the amount
/// other players' absorbs took.</item>
/// <item>A hit's class is its creature ability's (the log's ability ID is a slot's <see cref="CreatureAbilitySlot.AbilityId"/>
/// or a hit's <see cref="CreatureAbilityHit.EffectId"/> + 1,000,000); an ability of no creature (0.7% of the unmitigated
/// amount) takes the log's rule of the replay's incoming hit terms.</item>
/// </list>
/// </summary>
public static class TankMemberShares
{
    /// <summary>
    /// Helena's shares: 20 whole-fight files, 1p7AXmHfwV9CYMxR fight 30, 8vb2pTAhFQRcktaD fight 2, D1fBhVPkwYKXWbpr fight 1,
    /// dBgbn8wD1RxL7Kma fight 9, gpfHLmTBrqcd3Zn4 fight 37, HgamNcX24tJ3qVQA fight 21, HrNZ6wQfFKGxybDR fight 1,
    /// mThk4v1f8WGbBd7Q fight 1, Prvc4XmbdHBaVRKy fight 12, pWmcV42K39GHTLQX fight 23, v8rhNxVc3PwDqzBA fight 4,
    /// w7khnMKAa4TxXrmC fight 23, WcTBrQNX46m9axqP fights 7 and 12, X82J6bGRNBracxLg fight 7, xkGbdm8aNDwTcgjF fights 2 and
    /// 17, XQHxvNmwRp8TcMJG fight 3, YFXWfABdbaMRPV6Q fight 6, yMAZVJL9hTpFjqbC fight 7. Unmitigated 971.3 M, 130.1 M and
    /// 77.5 M by class.
    /// </summary>
    public static readonly DamageTakenShares Helena = new(0.0523, 0.1033, 0.2063);

    /// <summary>
    /// Meiko's shares: 16 whole-fight files, 2NwV9b6jdhFnzXJk fight 2, 3M2vWr8taxVfTQFY fight 53, 7Zmfx9gq6HjvThzc fights 1
    /// and 2, BWFTRPJkz24QLjxM fight 2, DYL3Ph6Fkgp8jVbw fight 1, fXyzwGcQkTrLD34R fight 4, GXFz3pZ94aQr2chV fight 3,
    /// gZdryvDb9th8XxqM fight 5, Hzc78X3TFPvMVnhb fight 3, kYCNMwGW6cRKngr2 fight 2, P1yMmDGAWhnHNXTQ fight 16,
    /// PFtrX9RZJxmv1QfT fight 2, PrW4639VM7hYFD2g fight 13, VTghN4MvYn73PW9k fight 1, xPntaRwjmCWcqVfg fight 3. Unmitigated
    /// 776.6 M, 131.5 M and 70.9 M by class.
    /// </summary>
    public static readonly DamageTakenShares Meiko = new(0.0531, 0.1185, 0.1839);

    /// <summary>
    /// Xavian's shares: 20 whole-fight files, 1cAfr4DvZKzMqV76 fight 10, 3ZFzwxmn4JaYqR12 fights 1 and 3, b649dhNptyW132Tm
    /// fight 5, CwmX2Tb8GA6hyc1v fight 8, d1LvbCpBWXRM8Hcm fight 14, Fc8v6yWxD14GQMnV fight 19, g6zBdpvJCmh2HfrD fight 31,
    /// gd6ByNrf81jc9aWw fight 3, MaFcV76YpJfBK4DW fight 7, n7zxK8harZT2wjDB fight 9, p8VJDcBdxa7ghqG3 fight 124,
    /// qrdKLXWa4yR81gHk fight 2, XyGpcHjNaAzgk7mW fights 20 and 22, Y4wpb2f3gc8LqJDX fights 14 and 25, YC861NTRgLbmw4Qa
    /// fight 31, zgxBpVKw2m71cDdk fight 5, zVQhq7LYC69mxATr fight 2. Unmitigated 1,324.5 M, 141.6 M and 114.6 M by class.
    /// </summary>
    public static readonly DamageTakenShares Xavian = new(0.0219, 0.0773, 0.1178);

    /// <summary>The shares of tank hero <paramref name="hero"/> (a hero record's name, any case); null for a hero with none.</summary>
    public static DamageTakenShares? For(string hero) => hero.ToLowerInvariant() switch
    {
        "helena" => Helena,
        "meiko" => Meiko,
        "xavian" => Xavian,
        _ => null,
    };
}
