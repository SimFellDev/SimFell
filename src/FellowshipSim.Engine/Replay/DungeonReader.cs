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

    public static DungeonProfile FromFight(JsonElement dungeonFight)
    {
        var raw = new RawFightValue(dungeonFight);
        var fight = raw["fight"];
        if (fight.Element.ValueKind != JsonValueKind.Object) throw new ArgumentException("The fight is missing.");
        double start = Num(fight["startTime"]), end = Num(fight["endTime"]);
        int gameDifficulty = Int(fight["difficultyLevel"]) ?? throw new ArgumentException("The fight has no difficulty level.");
        int difficulty = LoggedDifficulty.Of(gameDifficulty, Int(fight["gameMode"]))?.Eternal
            ?? throw new ArgumentException(LoggedDifficulty.Problem(gameDifficulty, Int(fight["gameMode"])));
        double Seconds(RawFightValue time) => (Num(time) - start) / 1000;

        var creatureOf = fight["enemyNPCs"].Items.ToDictionary(n => (int)Num(n["id"]), n => Int(n["gameID"]) ?? 0);
        var leftOut = new SortedSet<string>(StringComparer.Ordinal);
        var deaths = new Dictionary<(int, int), double>();
        var names = new Dictionary<(int, int), string>();
        foreach (var death in raw["enemy_deaths"].Items.OrderBy(d => Num(d["timestamp"])))
        {
            var key = ((int)Num(death["id"]), Int(death["instance"]) ?? 1);
            if (!creatureOf.ContainsKey(key.Item1) || !deaths.TryAdd(key, Seconds(death["timestamp"]))) continue;
            names[key] = Str(death["name"]).TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        }
        CodexCreature? Creature((int Id, int Instance) key)
        {
            if (GameCreatures.ById(creatureOf[key.Id]) is { } creature) return creature;
            leftOut.Add(names.TryGetValue(key, out var name) && name.Length > 0 ? name : $"actor {key.Id}");
            return null;
        }

        var placements = GameDungeon.ById(Int(fight["gameZone"]["id"]) ?? 0)?.Placements ?? [];
        var packOf = DungeonPacks.Of(placements);
        var taken = new bool[placements.Count];
        var packOpened = new Dictionary<int, double>();
        var groups = new Dictionary<string, Group>();
        var lastSpawn = new Dictionary<int, (double At, string Group)>();
        var met = new HashSet<(int, int)>();
        foreach (var contact in raw["enemy_contacts"].Items.OrderBy(c => Num(c["first"])))
        {
            var key = ((int)Num(contact["id"]), Int(contact["instance"]) ?? 1);
            if (!creatureOf.ContainsKey(key.Item1) || !met.Add(key) || Creature(key) is not { } creature) continue;
            double first = Seconds(contact["first"]);
            double last = deaths.TryGetValue(key, out double died) ? died : Seconds(contact["last"]);
            double x = Num(contact["y"]), y = Num(contact["x"]);
            int nearest = -1, open = -1;
            double nearestDistance = PlacementRange, openDistance = double.MaxValue;
            for (int i = 0; i < placements.Count; i++)
            {
                if (taken[i] || placements[i].CreatureId != creature.Id) continue;
                double distance = DungeonPacks.Distance(placements[i].X, placements[i].Y, x, y);
                if (distance <= nearestDistance) (nearest, nearestDistance) = (i, distance);
                if (packOpened.TryGetValue(packOf[i], out double opened) && first - opened <= PackOpenSeconds && distance < openDistance)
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
                group = lastSpawn.TryGetValue(creature.Id, out var spawn) && first - spawn.At <= SpawnSeconds ? spawn.Group : $"spawn {key}";
                lastSpawn[creature.Id] = (first, group);
            }
            if (!groups.TryGetValue(group, out var g)) groups[group] = g = new Group(first);
            g.Add(creature, first, last);
        }
        if (groups.Count == 0) throw new ArgumentException("The fight has no enemy the player met.");
        foreach (var (key, died) in deaths)
        {
            if (met.Contains(key) || Creature(key) is not { } creature) continue;
            groups.Values.MinBy(g => g.Distance(died))!.Add(creature, null, died);
        }

        var pulls = groups.Values.OrderBy(g => g.Start).ToList();
        int lastBossPull = pulls.FindLastIndex(p => p.Enemies.Any(e => IsBoss(e.Creature)));
        var profilePulls = new List<DungeonPull>();
        double inCombatUntil = double.NegativeInfinity;
        for (int i = 0; i < pulls.Count; i++)
        {
            var pull = pulls[i];
            string name = (i + 1).ToString(CultureInfo.InvariantCulture);
            double duration = Math.Max(0.1, Math.Round(pull.End - pull.Start, 1));
            var creatures = pull.Enemies.GroupBy(e => e.Creature.Id).Select(g => (g.First().Creature, Enemies: g.ToList())).ToList();
            var enemyGroups = creatures
                .SelectMany(c => Lines(c.Creature, c.Enemies.Select(e => ((e.First ?? pull.Start) - pull.Start, e.Last - pull.Start)), duration))
                .OrderBy(g => g.Boss)
                .ToList();
            double downtime = 0;
            if (i > 0 && pull.Start < inCombatUntil)
            {
                double offset = Math.Round((pull.Start - pulls[i - 1].Start) * 1000);
                profilePulls[^1] = profilePulls[^1] with { Join = new PullJoin(name, OffsetMs: offset) };
            }
            else if (i > 0) downtime = Math.Round(pull.Start - inCombatUntil, 1);
            inCombatUntil = Math.Max(inCombatUntil, pull.End);
            var bosses = creatures.Where(c => IsBoss(c.Creature)).Select(c => c.Creature.Name).Distinct().ToList();
            string label = bosses.Count > 0 ? string.Join(" and ", bosses) : string.Join(", ", creatures.Select(c => $"{c.Enemies.Count} {c.Creature.Name}"));
            profilePulls.Add(new DungeonPull(name, enemyGroups, duration, downtime,
                Final: i == lastBossPull, Comment: $"{label}, {Clock(pull.Start)} in the log"));
        }

        double seconds = (end - start) / 1000;
        double timeLimit = Math.Max(DungeonProfile.DefaultTimeLimitSeconds, Math.Ceiling(seconds * TimeLimitShare / 60) * 60);
        string zone = Str(fight["gameZone"]["name"]);
        string damageOf = raw["contact_player"].IsNull ? "the party's" : $"{Str(raw["contact_player"]["name"])}'s";
        string comment = $"From FellowshipLogs report {Str(raw["report_code"])}, fight {Num(fight["id"])} ({Clock(seconds)}), " +
                         $"with {damageOf} damage events.";
        if (leftOut.Count > 0) comment += $"\nEnemies without game data: {string.Join(", ", leftOut)}.";
        var affixes = raw["affixes"].Items.Select(a => DungeonAffix.ById(Int(a) ?? 0)?.Key).OfType<string>().Distinct().ToList();
        return new DungeonProfile(zone.Length > 0 ? zone : Str(fight["name"]), timeLimit, profilePulls, difficulty, comment, affixes);
    }

    private static IEnumerable<EnemyGroup> Lines(CodexCreature creature, IEnumerable<(double FirstSeen, double Dies)> enemies, double duration)
    {
        bool boss = IsBoss(creature);
        var lines = new List<List<(double FirstSeen, double Dies)>>();
        foreach (var enemy in enemies.OrderBy(e => e.FirstSeen).ThenBy(e => e.Dies))
        {
            var line = boss ? null : lines.FirstOrDefault(l => l.All(other =>
                Math.Abs(other.FirstSeen - enemy.FirstSeen) <= LineSeconds && Math.Abs(other.Dies - enemy.Dies) <= LineSeconds));
            if (line == null) lines.Add(line = []);
            line.Add(enemy);
        }
        foreach (var line in lines)
        {
            double firstSeen = Math.Round(line.Average(e => e.FirstSeen), 1), dies = Math.Min(duration, Math.Round(line.Average(e => e.Dies), 1));
            if (dies <= firstSeen)
            {
                dies = Math.Max(dies, 0.1);
                firstSeen = Math.Min(firstSeen, Math.Round(dies - 0.1, 1));
            }
            yield return new EnemyGroup(line.Count, creature.Name, creature.SpiritPoints, creature.Id == AnomalousOrbGameCreature.ID,
                HitPoints: Math.Round(creature.BaseHealth, 2), Boss: boss, FirstSeenSeconds: firstSeen, DiesSeconds: dies == duration ? null : dies,
                CreatureId: creature.Id);
        }
    }

    private static bool IsBoss(CodexCreature creature) => creature.Rank == CreatureRank.Boss;

    private static string Clock(double seconds) => $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";

    private sealed class Group(double start)
    {
        public readonly List<(CodexCreature Creature, double? First, double Last)> Enemies = [];
        public double Start = start, End = start;

        public void Add(CodexCreature creature, double? first, double last)
        {
            Enemies.Add((creature, first, last));
            Start = Math.Min(Start, first ?? last);
            End = Math.Max(End, last);
        }

        public double Distance(double t) => t < Start ? Start - t : t > End ? t - End : 0;
    }
}
