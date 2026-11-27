using System.Text.Json.Nodes;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The <c>party_member</c> lines of a logged run: a line for each player of a whole-fight file's <see cref="FightParty"/>
/// other than the simulated player, with the player's name, the role and name of the hero's record, the Stamina at which the
/// record gives the health of the player's <c>combatantinfo</c> (<see cref="StaminaOf"/>), and its Armor. A tank's line has the weapon of its <c>combatantinfo</c>
/// (<see cref="CharacterReader.FromCombatantInfo"/>), for its effects on the enemies.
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
        return [.. party.Members.Where(m => m.ActorId != playerId).Select(m => Line(wholeFight, m))];
    }

    /// <summary>The lines for the other players, besides the player named <paramref name="player"/> (the first, for a name two players have).</summary>
    public static IReadOnlyList<PartyMemberLine> FromFight(ReadOnlyMemory<byte> wholeFight, string player)
    {
        var party = FightParty.Read(wholeFight);
        var self = party.Members.FirstOrDefault(m => m.Name.Equals(player, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"The fight has no player named {player}.");
        return [.. party.Members.Where(m => m != self).Select(m => Line(wholeFight, m))];
    }

    private static PartyMemberLine Line(ReadOnlyMemory<byte> wholeFight, FightPartyMember member)
    {
        var record = GameHeroData.ByName(member.Hero) ?? throw new ArgumentException($"{member.Name}'s hero {member.Hero} has no hero record.");
        int? weapon = null;
        if (record.Role == Role.Tank && CombatantInfo(wholeFight, member.ActorId) is { } info
            && CharacterReader.FromCombatantInfo(info, member.Name, record.Name).WeaponAbilityId is var id and not 0)
        {
            weapon = id;
        }
        return new PartyMemberLine(member.Name, record.Role, record.Name, StaminaOf(member, record), member.Armor, WeaponAbilityId: weapon);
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

    /// <summary>The first <c>combatantinfo</c> event of the player with actor ID <paramref name="actorId"/>; null for none.</summary>
    private static JsonObject? CombatantInfo(ReadOnlyMemory<byte> wholeFight, int actorId)
    {
        JsonObject? info = null;
        var head = RawFightHead.Read(wholeFight.Span);
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            if (info != null || e.Type != RawEventType.CombatantInfo || e.SourceId != actorId) return;
            info = JsonNode.Parse(wholeFight.Span[e.Start..(e.Start + e.Length)])!.AsObject();
        });
        return info;
    }
}
