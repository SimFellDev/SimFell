using System.Text.Json;
using FellowshipSim.Core.Import;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

public sealed class FightParty
{
    private FightParty(IReadOnlyList<FightPartyMember> members) => Members = members;

    public IReadOnlyList<FightPartyMember> Members { get; }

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
                Num(info["stamina"]), Num(info["crit"]), Num(info["haste"]), Num(info["expertise"]), Num(info["spirit"]),
                PrimaryStat: Math.Max(Num(info["strength"]), Math.Max(Num(info["agility"]), Num(info["intellect"]))));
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
