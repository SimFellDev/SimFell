using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The <c>party_member</c> lines of a logged run: a line for each player of a whole-fight file's <see cref="FightParty"/>
/// other than the simulated player, with the player's name, the role and name of the hero's record, and the Stamina and Armor
/// of the player's <c>combatantinfo</c>.
/// </summary>
public static class PartyReader
{
    /// <summary>
    /// The lines for the other players of a whole-fight file's UTF-8 JSON, in the order of their actor IDs, besides the player
    /// with actor ID <paramref name="playerId"/>. An <see cref="ArgumentException"/> for a file with no such player, and for a
    /// player whose hero has no record.
    /// </summary>
    public static IReadOnlyList<PartyMemberLine> FromFight(ReadOnlyMemory<byte> wholeFight, int playerId)
    {
        var party = FightParty.Read(wholeFight);
        if (party.Members.All(m => m.ActorId != playerId)) throw new ArgumentException($"The fight has no player with actor ID {playerId}.");
        return [.. party.Members.Where(m => m.ActorId != playerId).Select(Line)];
    }

    /// <summary>The lines for the other players, besides the player named <paramref name="player"/> (the first, for a name two players have).</summary>
    public static IReadOnlyList<PartyMemberLine> FromFight(ReadOnlyMemory<byte> wholeFight, string player)
    {
        var party = FightParty.Read(wholeFight);
        var self = party.Members.FirstOrDefault(m => m.Name.Equals(player, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"The fight has no player named {player}.");
        return [.. party.Members.Where(m => m != self).Select(Line)];
    }

    private static PartyMemberLine Line(FightPartyMember member)
    {
        var record = GameHeroData.ByName(member.Hero) ?? throw new ArgumentException($"{member.Name}'s hero {member.Hero} has no hero record.");
        return new PartyMemberLine(member.Name, record.Role, record.Name, member.Stamina, member.Armor);
    }
}
