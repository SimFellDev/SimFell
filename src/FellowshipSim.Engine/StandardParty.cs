using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine;

public static class StandardParty
{
    public const string Tank = "Helena";

    public const string Healer = "Vigour";

    public const string FirstDps = "Elarion";

    public const string SecondDps = "Mara";

    public static string HeroOf(Role role) => role switch
    {
        Role.Tank => Tank,
        Role.Healer => Healer,
        _ => FirstDps,
    };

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
