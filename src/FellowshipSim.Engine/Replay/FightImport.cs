using System.Text.Json;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The profile of a character in a logged fight (<see cref="ISimEngine.ImportFightAsync"/>): <see cref="SimProfile.FromFight"/>
/// of a whole-fight file, with <c>incoming_damage=true</c> for a hero of role tank or healer, as text.
/// </summary>
public static class FightImport
{
    /// <summary>
    /// The profile of the character <paramref name="profile"/> with <paramref name="settings"/>, played by the player with actor
    /// ID <paramref name="playerId"/> in a whole-fight file's UTF-8 JSON: the fight's dungeon, the other players'
    /// <c>party_member</c> lines and, for a hero of role tank or healer, the party's <c>incoming_hit</c> lines with
    /// <c>incoming_damage=true</c>. A player's slice of a fight for a tank or healer hero (<see cref="OnePlayersEventsProblem"/>),
    /// a file the readers cannot read, or a file with no such player gives the <see cref="ImportedProfile.Problem"/>.
    /// </summary>
    public static ImportedProfile Run(ReadOnlyMemory<byte> wholeFight, int playerId, SimcProfile profile, SimSettings settings)
    {
        try
        {
            // The pattern's lines act in a sim with incoming damage, which is a tank's or a healer's. They read the party's hits
            // taken, which a player's slice lacks; its dungeon and party read as a whole fight's.
            bool takesHits = GameHeroData.ByName(profile.Build.Hero)?.Role is Role.Tank or Role.Healer;
            if (takesHits && !HasThePartysEvents(wholeFight)) return new ImportedProfile(null, OnePlayersEventsProblem, null);
            var imported = SimProfile.FromFight(profile, takesHits ? settings with { IncomingDamage = true } : settings, wholeFight, playerId);
            return new ImportedProfile(imported.Format(), null, CurrentPatch(wholeFight));
        }
        catch (Exception e) when (e is ArgumentException or FormatException or JsonException)
        {
            return new ImportedProfile(null, e.Message, null);
        }
    }

    /// <summary>
    /// The problem of a player's slice of a fight (<c>&lt;report&gt;_fight&lt;N&gt;_p&lt;player&gt;.raw.json</c>): its damage
    /// events are the player's alone, so the party's hits taken are not in it.
    /// </summary>
    public const string OnePlayersEventsProblem =
        "The fight has one player's damage events alone: an import reads the fight's party download, every party member's events (<report>_fight<N>.raw.json).";

    // True for a fight whose damage events have two party members or more, as a source or a target: a player's slice has the
    // player's alone.
    internal static bool HasThePartysEvents(ReadOnlyMemory<byte> wholeFight)
    {
        var members = FightParty.Read(wholeFight).Members.Select(m => m.ActorId).ToHashSet();
        var seen = new HashSet<int>();
        RawEvents.ForEach(wholeFight, RawFightHead.Read(wholeFight.Span).EventsStart, (in RawEvent e) =>
        {
            if (e.Type != RawEventType.Damage || seen.Count > 1) return;
            if (e.SourceId is { } source && members.Contains(source)) seen.Add(source);
            if (e.TargetId is { } target && members.Contains(target)) seen.Add(target);
        });
        return seen.Count > 1;
    }

    // True for a fight of the patch the engine models, and for a fight with no report start time.
    internal static bool CurrentPatch(ReadOnlyMemory<byte> wholeFight)
    {
        var start = RawFightHead.Read(wholeFight.Span)["report_start_time"];
        return start.IsNull || GamePatch.Current.Covers(DateTimeOffset.FromUnixTimeMilliseconds((long)RawFightValue.Num(start)).UtcDateTime, null);
    }
}
