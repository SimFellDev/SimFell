using System.Globalization;
using System.Text.Json;

using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

public static class DungeonReader
{
    public const double TimeLimitShare = 1.5;

    public const double PlacementRange = 4000;

    public const double PackOpenSeconds = 30;

    public const double SpawnSeconds = 3;

    public const double LineSeconds = 2;

    private const double ProfileTimeStep = 0.1;

    private const int HitPointDigits = 2;

    public static DungeonProfile FromFight(JsonElement dungeonFight)
    {
        var raw = new RawFightValue(dungeonFight);
        var fight = raw[RawFightFile.Fight];
        if (fight.Element.ValueKind != JsonValueKind.Object) throw new ArgumentException("The fight is missing.");
        var start = Num(fight[FellowshipLogsFields.StartTime]);
        var end = Num(fight[FellowshipLogsFields.EndTime]);
        var gameDifficulty = Int(fight[FellowshipLogsFields.DifficultyLevel]) ?? throw new ArgumentException("The fight has no difficulty level.");
        var difficulty = LoggedDifficulty.Of(gameDifficulty, Int(fight[FellowshipLogsFields.GameMode]))?.Eternal
            ?? throw new ArgumentException(LoggedDifficulty.Problem(gameDifficulty, Int(fight[FellowshipLogsFields.GameMode])));
        double Seconds(RawFightValue time) => (Num(time) - start) / SimTime.MillisecondsPerSecond;

        var creatureOf = fight[FellowshipLogsFields.EnemyNpcs].Items.ToDictionary(n => (int)Num(n[FellowshipLogsFields.Id]), n => Int(n[FellowshipLogsFields.GameId]) ?? 0);
        var leftOut = new SortedSet<string>(StringComparer.Ordinal);
        var deaths = new Dictionary<EnemyInstance, double>();
        var names = new Dictionary<EnemyInstance, string>();
        foreach (var death in raw[DungeonFightFile.EnemyDeaths].Items.OrderBy(d => Num(d[FellowshipLogsFields.Timestamp])))
        {
            var key = new EnemyInstance((int)Num(death[FellowshipLogsFields.Id]), Int(death[FellowshipLogsFields.Instance]) ?? 1);
            if (!creatureOf.ContainsKey(key.Id) || !deaths.TryAdd(key, Seconds(death[FellowshipLogsFields.Timestamp]))) continue;
            names[key] = Str(death[FellowshipLogsFields.Name]).TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        }
        CodexCreature? Creature(EnemyInstance key)
        {
            if (GameCreatures.ById(creatureOf[key.Id]) is { } creature) return creature;
            leftOut.Add(names.TryGetValue(key, out var name) && name.Length > 0 ? name : $"actor {key.Id}");
            return null;
        }

        var placements = GameDungeon.ById(Int(fight[FellowshipLogsFields.GameZone][FellowshipLogsFields.Id]) ?? 0)?.Placements ?? [];
        var packOf = DungeonPacks.Of(placements);
        var taken = new bool[placements.Count];
        var packOpened = new Dictionary<int, double>();
        var groups = new Dictionary<string, Group>();
        var lastSpawn = new Dictionary<int, Spawn>();
        var met = new HashSet<EnemyInstance>();
        foreach (var contact in raw[DungeonFightFile.EnemyContacts].Items.OrderBy(c => Num(c[DungeonFightFile.First])))
        {
            var key = new EnemyInstance((int)Num(contact[FellowshipLogsFields.Id]), Int(contact[FellowshipLogsFields.Instance]) ?? 1);
            if (!creatureOf.ContainsKey(key.Id) || !met.Add(key) || Creature(key) is not { } creature) continue;
            var first = Seconds(contact[DungeonFightFile.First]);
            var last = deaths.TryGetValue(key, out var died) ? died : Seconds(contact[DungeonFightFile.Last]);
            var positionX = Num(contact[FellowshipLogsFields.PositionY]);
            var positionY = Num(contact[FellowshipLogsFields.PositionX]);
            var nearest = -1;
            var open = -1;
            var nearestDistance = PlacementRange;
            var openDistance = double.MaxValue;
            for (var i = 0; i < placements.Count; i++)
            {
                if (taken[i] || placements[i].CreatureId != creature.Id) continue;
                var distance = DungeonPacks.Distance(placements[i].PositionX, placements[i].PositionY, positionX, positionY);
                if (distance <= nearestDistance) (nearest, nearestDistance) = (i, distance);
                if (packOpened.TryGetValue(packOf[i], out var opened) && first - opened <= PackOpenSeconds && distance < openDistance)
                {
                    (open, openDistance) = (i, distance);
                }
            }
            string group;
            if ((nearest >= 0 ? nearest : open) is var placement and >= 0)
            {
                taken[placement] = true;
                packOpened.TryAdd(packOf[placement], first);
                group = $"pack {packOf[placement]}";
            }
            else
            {
                group = lastSpawn.TryGetValue(creature.Id, out var spawn) && first - spawn.At <= SpawnSeconds ? spawn.Group : $"spawn ({key.Id}, {key.Instance})";
                lastSpawn[creature.Id] = new Spawn(first, group);
            }
            if (!groups.TryGetValue(group, out var existing)) groups[group] = existing = new Group(first);
            existing.Add(creature, first, last);
        }
        if (groups.Count == 0) throw new ArgumentException("The fight has no enemy the player met.");
        foreach (var (key, died) in deaths)
        {
            if (met.Contains(key) || Creature(key) is not { } creature) continue;
            groups.Values.MinBy(g => g.Distance(died))!.Add(creature, null, died);
        }

        var pulls = groups.Values.OrderBy(g => g.Start).ToList();
        var lastBossPull = pulls.FindLastIndex(p => p.Enemies.Any(e => IsBoss(e.Creature)));
        var profilePulls = new List<DungeonPull>();
        var inCombatUntil = double.NegativeInfinity;
        for (var i = 0; i < pulls.Count; i++)
        {
            var pull = pulls[i];
            var name = (i + 1).ToString(CultureInfo.InvariantCulture);
            var duration = Math.Max(ProfileTimeStep, Math.Round(pull.End - pull.Start, 1));
            var creatures = pull.Enemies.GroupBy(e => e.Creature.Id).Select(g => new CreatureEnemies(g.First().Creature, g.ToList())).ToList();
            var enemyGroups = creatures
                .SelectMany(c => Lines(c.Creature, c.Enemies.Select(e => new EnemySpan((e.First ?? pull.Start) - pull.Start, e.Last - pull.Start)), duration))
                .OrderBy(g => g.Boss)
                .ToList();
            var downtime = 0.0;
            if (i > 0 && pull.Start < inCombatUntil)
            {
                var offset = Math.Round((pull.Start - pulls[i - 1].Start) * SimTime.MillisecondsPerSecond);
                profilePulls[^1] = profilePulls[^1] with { Join = new PullJoin(name, OffsetMs: offset) };
            }
            else if (i > 0) downtime = Math.Round(pull.Start - inCombatUntil, 1);
            inCombatUntil = Math.Max(inCombatUntil, pull.End);
            var bosses = creatures.Where(c => IsBoss(c.Creature)).Select(c => c.Creature.Name).Distinct().ToList();
            var label = bosses.Count > 0 ? string.Join(" and ", bosses) : string.Join(", ", creatures.Select(c => $"{c.Enemies.Count} {c.Creature.Name}"));
            profilePulls.Add(new DungeonPull(name, enemyGroups, duration, downtime,
                Final: i == lastBossPull, Comment: $"{label}, {Clock(pull.Start)} in the log"));
        }

        var seconds = (end - start) / SimTime.MillisecondsPerSecond;
        var timeLimit = Math.Max(DungeonProfile.DefaultTimeLimitSeconds, Math.Ceiling(seconds * TimeLimitShare / SimTime.SecondsPerMinute) * SimTime.SecondsPerMinute);
        var zone = Str(fight[FellowshipLogsFields.GameZone][FellowshipLogsFields.Name]);
        var damageOf = raw[DungeonFightFile.ContactPlayer].IsNull ? "the party's" : $"{Str(raw[DungeonFightFile.ContactPlayer][FellowshipLogsFields.Name])}'s";
        var comment = $"From FellowshipLogs report {Str(raw[RawFightFile.ReportCode])}, fight {Num(fight[FellowshipLogsFields.Id])} ({Clock(seconds)}), " +
                         $"with {damageOf} damage events.";
        if (leftOut.Count > 0) comment += $"\nEnemies without game data: {string.Join(", ", leftOut)}.";
        var affixes = raw[FellowshipLogsFields.Affixes].Items.Select(a => DungeonAffix.ById(Int(a) ?? 0)?.Key).OfType<string>().Distinct().ToList();
        return new DungeonProfile(zone.Length > 0 ? zone : Str(fight[FellowshipLogsFields.Name]), timeLimit, profilePulls, difficulty, comment, affixes);
    }

    private static IEnumerable<EnemyGroup> Lines(CodexCreature creature, IEnumerable<EnemySpan> enemies, double duration)
    {
        var boss = IsBoss(creature);
        var lines = new List<List<EnemySpan>>();
        foreach (var enemy in enemies.OrderBy(e => e.FirstSeen).ThenBy(e => e.Dies))
        {
            var line = boss ? null : lines.FirstOrDefault(l => l.All(other =>
                Math.Abs(other.FirstSeen - enemy.FirstSeen) <= LineSeconds && Math.Abs(other.Dies - enemy.Dies) <= LineSeconds));
            if (line == null) lines.Add(line = []);
            line.Add(enemy);
        }
        foreach (var line in lines)
        {
            var firstSeen = Math.Round(line.Average(e => e.FirstSeen), 1);
            var dies = Math.Min(duration, Math.Round(line.Average(e => e.Dies), 1));
            if (dies <= firstSeen)
            {
                dies = Math.Max(dies, ProfileTimeStep);
                firstSeen = Math.Min(firstSeen, Math.Round(dies - ProfileTimeStep, 1));
            }
            yield return new EnemyGroup(line.Count, creature.Name, creature.SpiritPoints, creature.Id == AnomalousOrbGameCreature.ID,
                HitPoints: Math.Round(creature.BaseHealth, HitPointDigits), Boss: boss, FirstSeenSeconds: firstSeen, DiesSeconds: dies == duration ? null : dies,
                CreatureId: creature.Id);
        }
    }

    private static bool IsBoss(CodexCreature creature) => creature.Rank == CreatureRank.Boss;

    private static string Clock(double seconds) => $"{(int)(seconds / SimTime.SecondsPerMinute)}:{(int)(seconds % SimTime.SecondsPerMinute):00}";

    private sealed class Group(double start)
    {
        public readonly List<GroupEnemy> Enemies = [];
        public double Start = start, End = start;

        public void Add(CodexCreature creature, double? first, double last)
        {
            Enemies.Add(new GroupEnemy(creature, first, last));
            Start = Math.Min(Start, first ?? last);
            End = Math.Max(End, last);
        }

        public double Distance(double time) => time < Start ? Start - time : time > End ? time - End : 0;
    }

    private readonly record struct Spawn(double At, string Group);

    private readonly record struct EnemySpan(double FirstSeen, double Dies);

    private readonly record struct CreatureEnemies(CodexCreature Creature, List<GroupEnemy> Enemies);

    private readonly record struct GroupEnemy(CodexCreature Creature, double? First, double Last);
}
