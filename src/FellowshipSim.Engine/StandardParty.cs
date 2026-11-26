using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine;

/// <summary>
/// The game's standard party: one tank, one healer and two DPS heroes, with the simulated hero in the place of its role. A
/// sim with <c>incoming_damage=true</c> and no <c>party_member</c> line has it (<see cref="SimSettings.PartyFor"/>).
/// </summary>
public static class StandardParty
{
    /// <summary>The tank hero of the standard party. Source: 20 of the 56 whole-fight files in data/fights have it, as many as Xavian and more than Meiko's 16.</summary>
    public const string Tank = "Helena";

    /// <summary>The healer hero of the standard party. Source: 26 of the 56 whole-fight files in data/fights have it, the most of the healers (Sylvie 21, Aeona 9).</summary>
    public const string Healer = "Vigour";

    /// <summary>The first DPS hero of the standard party. Source: 25 of the 56 whole-fight files in data/fights have it, the most of the DPS heroes.</summary>
    public const string FirstDps = "Elarion";

    /// <summary>The second DPS hero of the standard party. Source: 21 of the 56 whole-fight files in data/fights have it, the second most of the DPS heroes (Ardeos 20).</summary>
    public const string SecondDps = "Mara";

    /// <summary>The default hero of <paramref name="role"/>: the hero of a <c>party_member</c> line with that role and no <c>hero</c> key.</summary>
    public static string HeroOf(Role role) => role switch
    {
        Role.Tank => Tank,
        Role.Healer => Healer,
        _ => FirstDps,
    };

    /// <summary>
    /// The members of the standard party besides a hero with role <paramref name="heroRole"/> named <paramref name="hero"/>: the
    /// other two roles and, for a DPS hero, one DPS hero, which is <see cref="FirstDps"/> unless the hero is that one. A tank
    /// or healer hero has both DPS heroes. Each member is named after its hero, with its role and hero written and its Stamina and
    /// Armor the simulated hero's.
    /// </summary>
    public static IReadOnlyList<PartyMemberLine> For(Role heroRole, string hero)
    {
        var members = new List<PartyMemberLine>();
        if (heroRole != Role.Tank) members.Add(Member(Role.Tank, Tank));
        if (heroRole != Role.Healer) members.Add(Member(Role.Healer, Healer));
        if (heroRole == Role.Dps)
        {
            members.Add(hero.Equals(FirstDps, StringComparison.OrdinalIgnoreCase) ? Member(Role.Dps, SecondDps) : Member(Role.Dps, FirstDps));
        }
        else
        {
            members.Add(Member(Role.Dps, FirstDps));
            members.Add(Member(Role.Dps, SecondDps));
        }
        return members;
    }

    private static PartyMemberLine Member(Role role, string hero) => new(hero, role, hero);
}
