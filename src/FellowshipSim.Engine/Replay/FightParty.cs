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
        var players = head[RawFightFile.Fight][FellowshipLogsFields.FriendlyPlayers].Items.Select(p => (int)Num(p)).ToHashSet();
        if (!head[RawFightFile.MasterData][FellowshipLogsFields.Actors].IsArray) throw new ArgumentException("The raw fight has no actors.");
        if (head.EventsStart < 0) throw new ArgumentException("The raw fight has no events.");
        var actors = head[RawFightFile.MasterData][FellowshipLogsFields.Actors].Items
            .Where(a => players.Contains((int)Num(a[FellowshipLogsFields.Id])) && LogActorTypes.Of(Str(a[FellowshipLogsFields.Type])) == LogActorType.Player)
            .ToDictionary(a => (int)Num(a[FellowshipLogsFields.Id]));

        var members = new SortedDictionary<int, FightPartyMember>();
        var maxHealth = new Dictionary<int, double>();
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            if (e.TargetId is { } target && e.TargetResources.HasMaxHitPoints && actors.ContainsKey(target))
                maxHealth[target] = Math.Max(maxHealth.GetValueOrDefault(target), e.TargetResources.MaxHitPoints);
            if (e.Type != RawEventType.CombatantInfo || e.SourceId is not { } id || members.ContainsKey(id) || !actors.TryGetValue(id, out var actor)) return;
            using var document = JsonDocument.Parse(wholeFight[e.Start..(e.Start + e.Length)]);
            var info = new RawFightValue(document.RootElement);
            members[id] = new FightPartyMember(id, Str(actor[FellowshipLogsFields.Name]), Str(actor[FellowshipLogsFields.SubType]), Num(info[CombatantInfoFields.Health]), Num(info[CombatantInfoFields.Armor]),
                Num(info[CombatantInfoFields.Stamina]), Num(info[CombatantInfoFields.Crit]), Num(info[CombatantInfoFields.Haste]), Num(info[CombatantInfoFields.Expertise]), Num(info[CombatantInfoFields.Spirit]),
                PrimaryStat: Math.Max(Num(info[CombatantInfoFields.Strength]), Math.Max(Num(info[CombatantInfoFields.Agility]), Num(info[CombatantInfoFields.Intellect]))));
        });
        foreach (var (id, actor) in actors)
        {
            if (members.ContainsKey(id) || GameHeroData.ByName(Str(actor[FellowshipLogsFields.SubType])) == null) continue;
            members[id] = new FightPartyMember(id, Str(actor[FellowshipLogsFields.Name]), Str(actor[FellowshipLogsFields.SubType]), maxHealth.GetValueOrDefault(id), 0, 0, 0, 0, 0, 0,
                HasCombatantInfo: false);
        }
        return new FightParty(members.Values.ToList());
    }
}
