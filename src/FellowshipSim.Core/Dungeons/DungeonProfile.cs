using System.Globalization;
using System.Text;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Dungeons;

public sealed record DungeonProfile(string Name, double TimeLimitSeconds, IReadOnlyList<DungeonPull> Pulls,
    int Difficulty = DungeonProfile.DefaultDifficulty, string? Comment = null, IReadOnlyList<string>? Affixes = null)
{
    public IReadOnlyList<string> Affixes { get; init { field = value; DungeonAffixes = AffixesOf(value); } } = Affixes ?? [];

    internal IReadOnlyList<DungeonAffix> DungeonAffixes { get; private init; } = AffixesOf(Affixes);

    private static IReadOnlyList<DungeonAffix> AffixesOf(IReadOnlyList<string>? keys) =>
        keys is not { Count: > 0 } ? [] : [.. keys.Select(DungeonAffix.ByKey).OfType<DungeonAffix>()];

    public const string AffixesKey = "affixes";

    public const double DefaultTimeLimitSeconds = 1800;

    public const int DefaultDifficulty = 14;

    public const string PullPrefix = "pull.";

    public const string BossPrefix = "boss.";

    public const string DungeonKey = "dungeon", DifficultyKey = "difficulty", TimeLimitKey = "time_limit";

    public const string CountKey = "count", NameKey = "name", CreatureKey = "creature", SpiritPointsKey = "spirit_points", PriorityKey = "priority",
        HitPointsKey = "hit_points", InterruptAbilityKey = "interrupt_ability", CooldownKey = "cooldown", CastTimeKey = "cast_time",
        FirstSeenKey = "first_seen", DiesKey = "dies";

    public const string DurationKey = "duration", DowntimeKey = "downtime", FinalKey = "final", ChainWithKey = "chain_with", PullWithKey = "pull_with",
        OffsetMsKey = "offset_ms", OffsetPctKey = "offset_pct", AfterDeathsKey = "after_deaths", AfterDeathsTotalKey = "after_deaths_total";

    private const int QuotedMinimumLength = 2;

    public static IReadOnlyList<string> Keys { get; } = [DungeonKey, DifficultyKey, TimeLimitKey, AffixesKey];

    public static IReadOnlyList<string> GroupKeys { get; } =
        [CountKey, NameKey, CreatureKey, SpiritPointsKey, PriorityKey, HitPointsKey, InterruptAbilityKey, CooldownKey, CastTimeKey, FirstSeenKey, DiesKey];

    public static IReadOnlyList<string> PullKeys { get; } =
        [DurationKey, DowntimeKey, FinalKey, ChainWithKey, PullWithKey, OffsetMsKey, OffsetPctKey, AfterDeathsKey, AfterDeathsTotalKey];

    public DifficultyLevel? Level => DifficultyScaling.At(Difficulty);

    public double HealthScale => Level?.Health ?? throw new InvalidOperationException(Problem());

    public double DamageScale => Level?.Damage ?? throw new InvalidOperationException(Problem());

    public DungeonPull? Pull(string name) => Pulls.FirstOrDefault(p => p.Name == name);

    public DungeonPull? TakenInBy(string name) => Pulls.FirstOrDefault(p => p.Join?.Pull == name);

    public IReadOnlyList<DungeonPull>? RunOrder()
    {
        var roots = Pulls.Where(p => TakenInBy(p.Name) == null).ToList();
        var order = new List<DungeonPull>();
        var emitted = new HashSet<string>();

        void Emit(DungeonPull root)
        {
            order.Add(root);
            emitted.Add(root.Name);
            var members = RunMembers(root);
            foreach (var chained in roots)
            {
                if (chained.ChainWith is { } chainTarget && !emitted.Contains(chained.Name) && members.Any(m => m.Name == chainTarget)) Emit(chained);
            }
        }

        foreach (var root in roots)
        {
            if (root.ChainWith == null && !emitted.Contains(root.Name)) Emit(root);
        }
        return order.Count == roots.Count && Pulls.All(p => RootOf(p) != null) ? order : null;
    }

    public IReadOnlyList<DungeonPull> RunMembers(DungeonPull root)
    {
        var members = new List<DungeonPull> { root };
        for (var pull = root; pull.Join is { } join && Pull(join.Pull) is { } joined && !members.Contains(joined); pull = joined)
        {
            members.Add(joined);
        }
        return members;
    }

    private DungeonPull? RootOf(DungeonPull pull)
    {
        var seen = new HashSet<string>();
        while (TakenInBy(pull.Name) is { } host)
        {
            if (!seen.Add(pull.Name)) return null;
            pull = host;
        }
        return pull;
    }

    public string? Problem()
    {
        if (Pulls.Count == 0) return "A dungeon has at least one pull.";
        if (!(TimeLimitSeconds > 0)) return "The time limit is more than 0 seconds.";
        if (Level == null) return $"The difficulty is an Eternal level from {DifficultyScaling.Levels[0].Eternal} to {DifficultyScaling.Levels[^1].Eternal}.";
        foreach (var pull in Pulls)
        {
            if (Pulls.Count(p => p.Name == pull.Name) > 1) return $"Pull {pull.Name}: two pulls have this name.";
            if (pull.Problem() is { } problem) return $"Pull {pull.Name}: {problem}.";
        }
        foreach (var pull in Pulls)
        {
            if (pull.Join is { } join && ReferenceProblem(pull, join.Pull, PullWithKey) is { } joinProblem) return joinProblem;
            if (pull.ChainWith is { } chain && ReferenceProblem(pull, chain, ChainWithKey) is { } chainProblem) return chainProblem;
            var takers = Pulls.Count(p => p.Join?.Pull == pull.Name);
            if (takers > 1) return $"Pull {pull.Name}: two pulls take it in with pull_with.";
            if (takers == 1 && pull.ChainWith != null) return $"Pull {pull.Name}: a pull taken in with pull_with has no chain_with.";
            if (pull.Join is { AfterDeaths: { Percent: false } deaths } && deaths.Value > pull.EnemyCount)
                return $"Pull {pull.Name}: after_deaths is at most the pull's {pull.EnemyCount} enemies.";
        }
        if (RunOrder() == null) return "The pulls refer to each other in a circle through pull_with and chain_with.";
        return null;
    }

    private string? ReferenceProblem(DungeonPull pull, string other, string key) =>
        other == pull.Name ? $"Pull {pull.Name}: {key} names the pull itself."
        : Pull(other) == null ? $"Pull {pull.Name}: {key} names pull {other}, and there is no pull {other}."
        : null;

    public static DungeonProfile Load(string path) => Parse(File.ReadAllText(path));

    public static DungeonProfile Parse(string text)
    {
        string? name = null;
        var timeLimit = DefaultTimeLimitSeconds;
        var difficulty = DefaultDifficulty;
        var affixes = new List<string>();
        var pulls = new OrderedDictionary<string, PullText>();
        var dungeonComment = new List<string>();
        var comment = new List<string>();
        PullText? lastPull = null;
        var lineNumber = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNumber++;
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('#'))
            {
                comment.Add(line[1..].TrimStart());
                continue;
            }
            var equalsIndex = line.IndexOf('=');
            if (equalsIndex <= 0) throw Error(lineNumber, line, "expected key=value");
            var key = line[..equalsIndex].Trim();
            var value = line[(equalsIndex + 1)..].Trim();
            try
            {
                switch (key)
                {
                    case DungeonKey:
                        name = Unquote(value);
                        break;
                    case TimeLimitKey:
                        timeLimit = Number(key, value);
                        break;
                    case DifficultyKey:
                        difficulty = Integer(key, value);
                        break;
                    case AffixesKey:
                        affixes = AffixList(value);
                        break;
                    default:
                        if (!key.StartsWith(PullPrefix, StringComparison.Ordinal))
                            throw new FormatException($"'{key}' is not a dungeon option ({string.Join(", ", Keys)}, {PullPrefix}X)");
                        var append = key.EndsWith('+');
                        var pullName = PullName(key[PullPrefix.Length..(append ? ^1 : ^0)]);
                        if (append && !pulls.ContainsKey(pullName)) throw new FormatException($"pull {pullName} has no pull.{pullName}= line before this one");
                        if (!append && pulls.ContainsKey(pullName)) throw new FormatException($"pull {pullName} starts twice");
                        if (!append) pulls[pullName] = new PullText();
                        lastPull = pulls[pullName];
                        var groups = lastPull.Groups.Count;
                        ParsePullLine(lastPull, value.StartsWith('/') ? value[1..] : value);
                        if (append && lastPull.Groups.Count > groups && comment.Count > 0)
                            lastPull.Groups[^1] = lastPull.Groups[^1] with { Comment = JoinComment(comment) };
                        else lastPull.Comment.AddRange(comment);
                        comment.Clear();
                        break;
                }
            }
            catch (FormatException exception)
            {
                throw Error(lineNumber, line, exception.Message);
            }
            dungeonComment.AddRange(comment);
            comment.Clear();
        }
        (lastPull?.Comment ?? dungeonComment).AddRange(comment);
        if (string.IsNullOrWhiteSpace(name)) throw new FormatException("The dungeon has no dungeon=<name> line.");
        if (pulls.Count == 0) throw new FormatException("The dungeon has no pull line.");
        foreach (var (pullName, pull) in pulls)
        {
            if (pull.Duration == null) throw new FormatException($"Pull {pullName} has no duration=<seconds>.");
        }
        var profile = new DungeonProfile(name, timeLimit, pulls.Select(p => p.Value.Pull(p.Key)).ToList(), difficulty,
            JoinComment(dungeonComment), affixes);
        foreach (var (pullName, pull) in pulls)
        {
            if (pull.TriggerWithoutJoin) throw new FormatException($"Pull {pullName}: a trigger needs pull_with.");
        }
        if (profile.Problem() is { } problem) throw new FormatException(problem);
        return profile;
    }

    private sealed class PullText
    {
        public readonly List<EnemyGroup> Groups = [];
        public double? Duration;
        public double Downtime;
        public string? ChainWith;
        public bool Final;
        public string? PullWith;
        public double? OffsetMs, OffsetPct;
        public DeathCount? AfterDeaths, AfterDeathsTotal;
        public readonly List<string> Comment = [];

        public bool TriggerWithoutJoin => PullWith == null && (OffsetMs != null || OffsetPct != null || AfterDeaths != null || AfterDeathsTotal != null);

        public DungeonPull Pull(string name) => new(name, Groups, Duration!.Value, Downtime, ChainWith, Final,
            PullWith is { } with ? new PullJoin(with, OffsetMs, OffsetPct, AfterDeaths, AfterDeathsTotal) : null, JoinComment(Comment));
    }

    private static string? JoinComment(List<string> lines) => lines.Count > 0 ? string.Join("\n", lines) : null;

    private static void AppendComment(StringBuilder text, string? comment)
    {
        foreach (var line in (comment ?? "").Split('\n').Select(c => c.TrimEnd()).Where(c => c.Length > 0))
        {
            text.Append("# ").Append(line).Append('\n');
        }
    }

    private static void ParsePullLine(PullText pull, string value)
    {
        if (value.Trim().Length == 0) return;
        var parts = SplitOptions(value);
        var boss = parts[0].StartsWith(BossPrefix, StringComparison.Ordinal);
        if (boss)
        {
            if (!int.TryParse(parts[0][BossPrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out _))
                throw new FormatException($"'{parts[0]}' is not boss.N");
            parts.RemoveAt(0);
        }
        int? count = boss ? 1 : null;
        string? name = null;
        var cooldown = 0.0;
        var castTime = EnemyCast.DefaultCastSeconds;
        double? hitPoints = null;
        double? spirit = null;
        double? dies = null;
        int? creature = null;
        var firstSeen = 0.0;
        var priority = false;
        var groupValues = false;
        string? ability = null;
        foreach (var option in parts)
        {
            var equalsIndex = option.IndexOf('=');
            if (equalsIndex <= 0) throw new FormatException($"expected option=value, not '{option}'");
            var key = option[..equalsIndex].Trim();
            var optionValue = option[(equalsIndex + 1)..].Trim();
            switch (key)
            {
                case CountKey when boss: throw new FormatException("a boss line is one boss, with no count");
                case CountKey: count = Integer(key, optionValue); break;
                case NameKey: name = Unquote(optionValue); groupValues = true; break;
                case CreatureKey: creature = Integer(key, optionValue); groupValues = true; break;
                case SpiritPointsKey: spirit = Number(key, optionValue); groupValues = true; break;
                case PriorityKey: priority = Integer(key, optionValue) != 0; groupValues = true; break;
                case HitPointsKey: hitPoints = Number(key, optionValue); groupValues = true; break;
                case InterruptAbilityKey: ability = Unquote(optionValue); groupValues = true; break;
                case CooldownKey: cooldown = Number(key, optionValue); groupValues = true; break;
                case CastTimeKey: castTime = Number(key, optionValue); groupValues = true; break;
                case FirstSeenKey: firstSeen = Number(key, optionValue); groupValues = true; break;
                case DiesKey: dies = Number(key, optionValue); groupValues = true; break;
                case DurationKey: pull.Duration = Number(key, optionValue); break;
                case DowntimeKey: pull.Downtime = Number(key, optionValue); break;
                case FinalKey: pull.Final = Integer(key, optionValue) != 0; break;
                case ChainWithKey: pull.ChainWith = PullName(optionValue); break;
                case PullWithKey: pull.PullWith = PullName(optionValue); break;
                case OffsetMsKey: pull.OffsetMs = Number(key, optionValue); break;
                case OffsetPctKey: pull.OffsetPct = Number(key, optionValue); break;
                case AfterDeathsKey: pull.AfterDeaths = DeathCount.Parse(key, optionValue); break;
                case AfterDeathsTotalKey: pull.AfterDeathsTotal = DeathCount.Parse(key, optionValue); break;
                default:
                    throw new FormatException($"'{key}' is not a pull option ({string.Join(", ", GroupKeys.Concat(PullKeys))})");
            }
        }
        if (count is not { } groupCount)
        {
            if (groupValues) throw new FormatException("an enemy group line starts with count= or boss.N");
            return;
        }
        if ((cooldown > 0 || castTime != EnemyCast.DefaultCastSeconds) && ability == null)
            throw new FormatException("cooldown and cast_time need interrupt_ability");
        pull.Groups.Add(new EnemyGroup(groupCount, name ?? "", spirit, priority, hitPoints, boss,
            ability != null ? new EnemyCast(ability, cooldown, castTime) : null, FirstSeenSeconds: firstSeen, DiesSeconds: dies, CreatureId: creature));
    }

    public string Format()
    {
        var text = new StringBuilder();
        AppendComment(text, Comment);
        text.Append(DungeonKey).Append('=').Append(Quote(Name)).Append('\n');
        text.Append(DifficultyKey).Append('=').Append(Invariant(Difficulty)).Append('\n');
        text.Append(TimeLimitKey).Append('=').Append(Invariant(TimeLimitSeconds)).Append('\n');
        if (Affixes.Count > 0) text.Append(AffixesKey).Append('=').Append(string.Join(',', Affixes)).Append('\n');
        foreach (var pull in Pulls)
        {
            AppendComment(text, pull.Comment);
            var options = PullOptions(pull);
            var first = true;
            if (options.Count > 0 || pull.Groups is [{ Comment: { } firstComment }, ..] && !string.IsNullOrWhiteSpace(firstComment))
            {
                text.Append(PullPrefix).Append(pull.Name).Append("=/").Append(string.Join(',', options)).Append('\n');
                first = false;
            }
            var boss = 0;
            foreach (var enemyGroup in pull.Groups)
            {
                if (!first) AppendComment(text, enemyGroup.Comment);
                text.Append(PullPrefix).Append(pull.Name).Append(first ? "=/" : "+=/");
                first = false;
                if (enemyGroup.Boss) text.Append(BossPrefix).Append(Invariant(++boss));
                else text.Append(CountKey).Append('=').Append(Invariant(enemyGroup.Count));
                text.Append(',').Append(NameKey).Append('=').Append(Quote(enemyGroup.Name));
                if (enemyGroup.CreatureId is { } creature) text.Append(',').Append(CreatureKey).Append('=').Append(Invariant(creature));
                if (enemyGroup.SpiritPoints is { } spirit) text.Append(',').Append(SpiritPointsKey).Append('=').Append(Invariant(spirit));
                if (enemyGroup.Priority) text.Append(',').Append(PriorityKey).Append("=1");
                if (enemyGroup.HitPoints is { } hp) text.Append(',').Append(HitPointsKey).Append('=').Append(Invariant(hp));
                if (enemyGroup.Cast is { } cast)
                {
                    text.Append(',').Append(InterruptAbilityKey).Append('=').Append(Quote(cast.Ability))
                        .Append(',').Append(CooldownKey).Append('=').Append(Invariant(cast.CooldownSeconds))
                        .Append(',').Append(CastTimeKey).Append('=').Append(Invariant(cast.CastSeconds));
                }
                if (enemyGroup.FirstSeenSeconds != 0) text.Append(',').Append(FirstSeenKey).Append('=').Append(Invariant(enemyGroup.FirstSeenSeconds));
                if (enemyGroup.DiesSeconds is { } dies) text.Append(',').Append(DiesKey).Append('=').Append(Invariant(dies));
                text.Append('\n');
            }
        }
        return text.ToString();
    }

    private static List<string> PullOptions(DungeonPull pull)
    {
        var options = new List<string>();
        options.Add($"{DurationKey}={Invariant(pull.DurationSeconds)}");
        if (pull.DowntimeSeconds != 0) options.Add($"{DowntimeKey}={Invariant(pull.DowntimeSeconds)}");
        if (pull.ChainWith is { } chain) options.Add($"{ChainWithKey}={chain}");
        if (pull.Final) options.Add($"{FinalKey}=1");
        if (pull.Join is { } join)
        {
            options.Add($"{PullWithKey}={join.Pull}");
            if (join.OffsetMs is { } offset) options.Add($"{OffsetMsKey}={Invariant(offset)}");
            if (join.OffsetPct is { } pct) options.Add($"{OffsetPctKey}={Invariant(pct)}");
            if (join.AfterDeaths is { } deaths) options.Add($"{AfterDeathsKey}={deaths}");
            if (join.AfterDeathsTotal is { } total) options.Add($"{AfterDeathsTotalKey}={total}");
        }
        return options;
    }

    private static List<string> SplitOptions(string value)
    {
        var parts = new List<string>();
        var part = new StringBuilder();
        var quoted = false;
        foreach (var character in value)
        {
            if (character == '"') quoted = !quoted;
            if (character == ',' && !quoted)
            {
                parts.Add(part.ToString().Trim());
                part.Clear();
            }
            else part.Append(character);
        }
        if (quoted) throw new FormatException("a quote has no closing quote");
        parts.Add(part.ToString().Trim());
        return parts;
    }

    private static string Invariant(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static double Number(string key, string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : throw new FormatException($"{key} is a number, not '{value}'");

    private static int Integer(string key, string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : throw new FormatException($"{key} is a whole number, not '{value}'");

    private static List<string> AffixList(string value)
    {
        var keys = value.Split(',').Select(k => k.Trim()).Where(k => k.Length > 0).ToList();
        foreach (var key in keys)
        {
            if (DungeonAffix.ByKey(key) == null)
                throw new FormatException($"'{key}' is not a dungeon affix ({string.Join(", ", DungeonAffix.All.Select(a => a.Key))})");
        }
        if (keys.Distinct().Count() != keys.Count) throw new FormatException("an affix is named twice");
        return keys;
    }

    private static string PullName(string value) =>
        DungeonPull.IsName(value) ? value : throw new FormatException($"'{value}' is not a pull name (letters, digits and '_')");

    private static string Unquote(string value) => value.Length >= QuotedMinimumLength && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;

    private static string Quote(string value) => value.Contains(',') || value.Contains('"') || value != value.Trim() ? $"\"{value}\"" : value;

    private static SimcLineException Error(int lineNumber, string line, string problem) =>
        new("Dungeon", lineNumber, line, problem);
}
