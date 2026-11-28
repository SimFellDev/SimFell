using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The <c>party_member</c> lines of a logged run: a line for each player of a whole-fight file's <see cref="FightParty"/>
/// other than the simulated player, with the player's name, the role and name of the hero's record, the Stamina at which the
/// record gives the health of the player's <c>combatantinfo</c> (<see cref="StaminaOf"/>), and its Armor. A player with no
/// <c>combatantinfo</c> (<see cref="FightPartyMember.HasCombatantInfo"/> false) has the Stamina of its hits' health and no
/// <c>armor</c> key, so its Armor is the simulated hero's.
/// <para>Each line has the member's terms from the fight's own log (<see cref="PartyLevels"/>, the simulated player as the
/// one whose heals and absorbs the sim casts, <see cref="MemberDamageTakenAuras"/> left out): a tank member's
/// <c>damage_taken</c> class share where the class has <see cref="MinClassHits"/> landed hits outside those auras, its hero's
/// share for the others; and every member's <c>sustain</c> where it has <see cref="MinSustainHits"/> hits, its hero's for a
/// member with fewer (no key).</para>
/// </summary>
public static class PartyReader
{
    /// <summary>
    /// The landed hits of a class a tank member's share takes from its own fight. A tank player's class share varies per file
    /// by 0.10 to 0.21 of its value over 6 to 19 files with thousands of hits each (pattern-model/party-terms.txt); at 200
    /// hits a share's count error is under a tenth of that spread. UNVERIFIED as a bound on any one fight's share.
    /// </summary>
    public const int MinClassHits = 200;

    /// <summary>The hits a member's sustain share takes from its own fight, on the same ground as <see cref="MinClassHits"/>.</summary>
    public const int MinSustainHits = 200;

    /// <summary>
    /// The lines for the other players of a whole-fight file's UTF-8 JSON, in the order of their actor IDs, besides the player
    /// with actor ID <paramref name="playerId"/>. An <see cref="ArgumentException"/> for a file with no such player, and for a
    /// player whose hero has no record.
    /// </summary>
    public static IReadOnlyList<PartyMemberLine> FromFight(ReadOnlyMemory<byte> wholeFight, int playerId)
    {
        var party = FightParty.Read(wholeFight);
        if (party.Members.All(m => m.ActorId != playerId)) throw new ArgumentException($"The fight has no player with actor ID {playerId}.");
        return Lines(wholeFight, party, playerId);
    }

    private static IReadOnlyList<PartyMemberLine> Lines(ReadOnlyMemory<byte> wholeFight, FightParty party, int playerId)
    {
        var levels = PartyLevels.Read(wholeFight, playerId, MemberDamageTakenAuras.All).Members.ToDictionary(m => m.ActorId);
        return [.. party.Members.Where(m => m.ActorId != playerId).Select(m => WithTerms(Line(m), levels[m.ActorId]))];
    }

    // The line with the member's own terms where its fight has enough hits.
    private static PartyMemberLine WithTerms(PartyMemberLine line, MemberLevels member)
    {
        double? sustain = member.HitCount >= MinSustainHits && member.BeforeAbsorbs > 0 ? Math.Round(member.Answered / member.BeforeAbsorbs, 4) : null;
        if (line.Role != Role.Tank || TankMemberShares.For(member.Hero) is not { } hero) return line with { Sustain = sustain };
        double Share(int c, double fallback) => member.LandedOutside[c] >= MinClassHits && member.UnmitigatedOutside[c] > 0
            ? Math.Round(member.BeforeAbsorbsOutside[c] / member.UnmitigatedOutside[c], 4) : fallback;
        var shares = new DamageTakenShares(Share(0, hero.PhysicalAutoAttack), Share(1, hero.Physical), Share(2, hero.Magic));
        return line with { DamageTaken = shares == hero ? null : shares, Sustain = sustain };
    }

    /// <summary>The lines for the other players, besides the player named <paramref name="player"/> (the first, for a name two players have).</summary>
    public static IReadOnlyList<PartyMemberLine> FromFight(ReadOnlyMemory<byte> wholeFight, string player)
    {
        var party = FightParty.Read(wholeFight);
        var self = party.Members.FirstOrDefault(m => m.Name.Equals(player, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"The fight has no player named {player}.");
        return Lines(wholeFight, party, self.ActorId);
    }

    private static PartyMemberLine Line(FightPartyMember member)
    {
        var record = GameHeroData.ByName(member.Hero) ?? throw new ArgumentException($"{member.Name}'s hero {member.Hero} has no hero record.");
        // A player with no combatantinfo has no Armor of its own, and its Stamina is that of its hits' health when they have one.
        if (!member.HasCombatantInfo)
            return new PartyMemberLine(member.Name, record.Role, record.Name, member.MaxHealth > record.BaseHealth ? StaminaOf(member, record) : null);
        return new PartyMemberLine(member.Name, record.Role, record.Name, StaminaOf(member, record), member.Armor);
    }

    /// <summary>
    /// The Stamina at which the member's record gives its <c>combatantinfo</c> health: (health − BaseHealth) /
    /// StaminaToMaxHealthMultiplier, to a whole Stamina (a line's text has whole numbers; a Stamina point is under 0.2% of
    /// a hero's health). The <c>combatantinfo</c> Stamina is the gear's alone: it leaves out the base Stamina
    /// (<see cref="StatBlock.BaseStamina"/>), the gem power overcap and Blood of the Undying, which the hero's own max health
    /// has (<see cref="HeroImporter"/>). Logs: the nine healer fights' non-hero members read 0.87 to 0.91 of their health
    /// with the gear's Stamina. A member with no health in its <c>combatantinfo</c> keeps the gear's Stamina.
    /// </summary>
    public static double StaminaOf(FightPartyMember member, GameHeroRecord record) =>
        member.MaxHealth > record.BaseHealth && record.StaminaToMaxHealthMultiplier > 0
            ? Math.Round((member.MaxHealth / StatBlock.InstanceMaxHealthMultiplier - record.BaseHealth) / record.StaminaToMaxHealthMultiplier)
            : member.Stamina;
}
