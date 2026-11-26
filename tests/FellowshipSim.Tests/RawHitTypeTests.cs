using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The <c>hitType</c> values of enemy-to-player damage in the whole-fight files of data/fights, each with a
/// <see cref="RawHitType"/> name. Without whole-fight files it does nothing.
/// </summary>
public class RawHitTypeTests(ITestOutputHelper output)
{
    [Fact]
    public void Every_HitType_On_Enemy_To_Player_Damage_Has_A_Name()
    {
        var counts = new SortedDictionary<int, long>();
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        foreach (string path in files)
        {
            byte[] raw = File.ReadAllBytes(path);
            var head = RawFightHead.Read(raw);
            var players = head["fight"]["friendlyPlayers"].Items.Select(p => (int)RawFightValue.Num(p)).ToHashSet();
            var enemies = head["fight"]["enemyNPCs"].Items.Select(n => (int)RawFightValue.Num(n["id"])).ToHashSet();
            RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
            {
                if (e.Type != RawEventType.Damage || e.SourceId is not { } source || e.TargetId is not { } target
                    || !enemies.Contains(source) || !players.Contains(target)) return;
                int hitType = e.HitType ?? -1;
                counts[hitType] = counts.GetValueOrDefault(hitType) + 1;
            });
        }

        foreach (var (hitType, count) in counts)
        {
            Assert.True(Enum.IsDefined((RawHitType)hitType), $"hitType {hitType} ({count} hits) has no RawHitType name.");
        }
        output.WriteLine(string.Join(", ", counts.Select(c => $"{(RawHitType)c.Key}: {c.Value}")));
    }

    [Theory]
    [InlineData(0, nameof(RawHitType.Miss))]
    [InlineData(1, nameof(RawHitType.Hit))]
    [InlineData(2, nameof(RawHitType.Critical))]
    [InlineData(4, nameof(RawHitType.Block))]
    [InlineData(7, nameof(RawHitType.Dodge))]
    [InlineData(8, nameof(RawHitType.Parry))]
    public void A_HitType_Value_Is_Its_Names_Number(int value, string name) => Assert.Equal(name, ((RawHitType)value).ToString());
}
