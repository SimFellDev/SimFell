using System.Text.Json;
using FellowshipSim.Core.Import;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The players of a whole-fight file (<c>FellowshipLogsReports.DownloadFightAsync</c> of a fight, or a file of
/// data/fights named <c>&lt;report&gt;_fight&lt;N&gt;.raw.json</c>). A member is a player of the fight's
/// <c>friendlyPlayers</c> with a <c>combatantinfo</c> event, or with a hero of a hero record
/// (<see cref="GameHeroData.ByName"/>) and no <c>combatantinfo</c>. Four files (b649dhNptyW132Tm fight 5, GXFz3pZ94aQr2chV
/// fight 3, P1yMmDGAWhnHNXTQ fight 16 and qrdKLXWa4yR81gHk fight 2) have a fifth player in <c>friendlyPlayers</c> with the
/// hero <c>Unknown</c> and no <c>combatantinfo</c>, who is no member. 2FWA9pVC1MjLKTzv fight 3 has Faeyurae the Mara in
/// <c>friendlyPlayers</c> with no <c>combatantinfo</c> and 228 hits taken: a member with its health from those hits
/// (<see cref="FightPartyMember.HasCombatantInfo"/> false).
/// </summary>
public sealed class FightParty
{
    private FightParty(IReadOnlyList<FightPartyMember> members) => Members = members;

    /// <summary>The members in the order of their actor IDs.</summary>
    public IReadOnlyList<FightPartyMember> Members { get; }

    /// <summary>The party of a whole-fight file's UTF-8 JSON; an <see cref="ArgumentException"/> for a file with no fight, actors or events.</summary>
    public static FightParty Read(ReadOnlyMemory<byte> wholeFight)
    {
        var head = RawFightHead.Read(wholeFight.Span);
        var players = head["fight"]["friendlyPlayers"].Items.Select(p => (int)Num(p)).ToHashSet();
        if (!head["master_data"]["actors"].IsArray) throw new ArgumentException("The raw fight has no actors.");
        if (head.EventsStart < 0) throw new ArgumentException("The raw fight has no events.");
        var actors = head["master_data"]["actors"].Items
            .Where(a => players.Contains((int)Num(a["id"])) && Str(a["type"]) == "Player")
            .ToDictionary(a => (int)Num(a["id"]));

        var members = new SortedDictionary<int, FightPartyMember>();
        var maxHealth = new Dictionary<int, double>();
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            if (e.TargetId is { } target && e.TargetResources.HasMaxHitPoints && actors.ContainsKey(target))
                maxHealth[target] = Math.Max(maxHealth.GetValueOrDefault(target), e.TargetResources.MaxHitPoints);
            if (e.Type != RawEventType.CombatantInfo || e.SourceId is not { } id || members.ContainsKey(id) || !actors.TryGetValue(id, out var actor)) return;
            using var document = JsonDocument.Parse(wholeFight[e.Start..(e.Start + e.Length)]);
            var info = new RawFightValue(document.RootElement);
            members[id] = new FightPartyMember(id, Str(actor["name"]), Str(actor["subType"]), Num(info["health"]), Num(info["armor"]),
                Num(info["stamina"]), Num(info["crit"]), Num(info["haste"]), Num(info["expertise"]), Num(info["spirit"]));
        });
        foreach (var (id, actor) in actors)
        {
            if (members.ContainsKey(id) || GameHeroData.ByName(Str(actor["subType"])) == null) continue;
            members[id] = new FightPartyMember(id, Str(actor["name"]), Str(actor["subType"]), maxHealth.GetValueOrDefault(id), 0, 0, 0, 0, 0, 0,
                HasCombatantInfo: false);
        }
        return new FightParty(members.Values.ToList());
    }
}
