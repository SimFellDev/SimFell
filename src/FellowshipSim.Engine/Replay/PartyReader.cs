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
