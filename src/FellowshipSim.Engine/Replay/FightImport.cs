using System.Text.Json;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

public static class FightImport
{
    public static ImportedProfile Run(ReadOnlyMemory<byte> wholeFight, int playerId, SimcProfile profile, SimSettings settings)
    {
        try
        {
            var takesHits = GameHeroData.ByName(profile.Build.Hero)?.Role is Role.Tank or Role.Healer;
            if (takesHits && !HasThePartysEvents(wholeFight)) return new ImportedProfile(null, OnePlayersEventsProblem, null);
            var imported = SimProfile.FromFight(profile, takesHits ? settings with { IncomingDamage = true } : settings, wholeFight, playerId);
            return new ImportedProfile(imported.Format(), null, CurrentPatch(wholeFight));
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or JsonException)
        {
            return new ImportedProfile(null, exception.Message, null);
        }
    }

    public const string OnePlayersEventsProblem =
        "The fight has one player's damage events alone: an import reads the fight's party download, every party member's events (<report>_fight<N>.raw.json).";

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

    internal static bool CurrentPatch(ReadOnlyMemory<byte> wholeFight)
    {
        var start = RawFightHead.Read(wholeFight.Span)[RawFightFile.ReportStartTime];
        return start.IsNull || GamePatch.Current.Covers(DateTimeOffset.FromUnixTimeMilliseconds((long)RawFightValue.Num(start)).UtcDateTime, null);
    }
}
