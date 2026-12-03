using System.Globalization;
using System.Text;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Engine;

public sealed record SimProfile(SimcProfile Profile, SimSettings Settings, IReadOnlySet<string> SettingKeys)
{
    public const string Iterations = "iterations";
    public const string Threads = "threads";
    public const string Seed = "seed";
    public const string Duration = "duration";
    public const string Targets = "targets";
    public const string LengthVariance = "length_variance";
    public const string HealthFollowsTime = "health_follows_time";
    public const string Boss = "boss";
    public const string StartingSpirit = "starting_spirit";
    public const string ReactionDelays = "reaction_delays";
    public const string ProcReaction = "proc_reaction";
    public const string TargetError = "target_error";
    public const string Deaths = "deaths";

    public const string IncomingDamage = "incoming_damage";

    public const string EnemyDifficulty = "enemy_difficulty";

    public const string ExternalHealingInterval = "external_healing_interval";

    public const string DamageSpread = "damage_spread", DamageIntervalSpread = "damage_interval_spread", DamageScale = "damage_scale";

    public const string IncomingHit = "incoming_hit";

    public const string IncomingHitDpsProblem = "incoming_hit is for a hero with role tank or healer";

    public const string Dungeon = "dungeon";

    public const string Party = "party_member";

    public const int DefaultIterations = 1000;

    public const int DefaultTargetErrorIterations = 1_000_000;

    public const double DefaultDurationSeconds = 300;

    private static readonly (string Key, Func<DamagePattern, double> Get, Func<DamagePattern, double, DamagePattern> With, Func<string, double> Read)[] PatternSettings =
    [
        (DamageSpread, p => p.Spread, (p, v) => p with { Spread = v }, Spread),
        (DamageIntervalSpread, p => p.IntervalSpread, (p, v) => p with { IntervalSpread = v }, Spread),
        (DamageScale, p => p.Scale, (p, v) => p with { Scale = v }, NonNegative),
    ];

    public static IReadOnlyList<string> PatternSettingNames { get; } = [.. PatternSettings.Select(s => s.Key)];

    public static IReadOnlyList<string> SettingNames { get; } =
        [Iterations, TargetError, Threads, Seed, Duration, Targets, LengthVariance, HealthFollowsTime, Boss, StartingSpirit, ReactionDelays, ProcReaction, Deaths, IncomingDamage, EnemyDifficulty,
         ExternalHealingInterval, .. PatternSettingNames];

    public static IReadOnlyList<string> BoolSettingNames { get; } = [HealthFollowsTime, Boss, ReactionDelays, Deaths, IncomingDamage];

    public const string IncomingDamageDpsProblem = "incoming_damage is for a hero with role tank or healer";

    public SimProfile(SimcProfile profile, SimSettings settings) : this(profile, settings, AllKeys(settings))
    {
    }

    public static SimProfile Load(string path) => Parse(File.ReadAllText(path));

    public static SimProfile FromFight(SimcProfile profile, SimSettings settings, ReadOnlyMemory<byte> wholeFight, int playerId)
    {
        using var document = WholeFight.ToDungeonFight(wholeFight);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var party = PartyReader.FromFight(wholeFight, playerId);
        var pattern = GameHeroData.ByName(profile.Build.Hero)?.Role is Role.Tank or Role.Healer
            ? (settings.Pattern ?? DamagePattern.Default) with { Hits = PatternReader.FromFight(wholeFight, playerId) }
            : settings.Pattern;
        return new SimProfile(profile, settings with { Dungeon = dungeon, DurationSeconds = dungeon.TimeLimitSeconds, TargetCount = 1, Party = party, Pattern = pattern });
    }

    public static SimProfile Parse(string text) => Parse(text, checkHeroRole: true);

    private static SimProfile Parse(string text, bool checkHeroRole)
    {
        string[] lines = text.Split('\n');
        var character = new string[lines.Length];
        var dungeon = new string[lines.Length];
        Array.Fill(character, "");
        Array.Fill(dungeon, "");
        var keys = new HashSet<string>();
        var values = new Dictionary<string, (int Line, string Text, string Value)>();
        var party = new List<PartyBlock>();
        var hits = new List<(int Line, string Text, string Value)>();
        var comments = new List<int>();
        string[]? last = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0)
            {
                if (last != null)
                {
                    foreach (int c in comments) last[c] = lines[c];
                    comments.Clear();
                }
                continue;
            }
            if (line.StartsWith('#'))
            {
                comments.Add(i);
                continue;
            }
            int eq = line.IndexOf('=');
            string key = eq > 0 ? line[..eq].Trim().TrimEnd('+') : "";
            string[] part;
            if (key == Party)
            {
                keys.Add(Party);
                party.Add(new PartyBlock(i + 1, line, line[(eq + 1)..].Trim(), []));
                comments.Clear();
                continue;
            }
            if (party.Count > 0 && PartyMemberLine.Keys.Contains(key))
            {
                party[^1].Lines.Add((i + 1, line, key, line[(eq + 1)..].Trim()));
                comments.Clear();
                continue;
            }
            if (party.Count == 0 && PartyMemberLine.MemberOnlyKeys.Contains(key)) throw Error(i + 1, line, MemberKeyProblem);
            if (party.Count > 0 && IsCharacterLine(line)) throw Error(i + 1, line, HeroLineAfterPartyProblem);
            if (key == IncomingHit)
            {
                keys.Add(IncomingHit);
                hits.Add((i + 1, line, line[(eq + 1)..].Trim()));
                comments.Clear();
                continue;
            }
            if (IsDungeonKey(key))
            {
                if (key == Dungeon) Array.Fill(dungeon, "");
                keys.Add(Dungeon);
                part = dungeon;
            }
            else if (IsSettingKey(key))
            {
                keys.Add(key);
                values[key] = (i + 1, line, line[(eq + 1)..].Trim());
                comments.Clear();
                continue;
            }
            else
            {
                part = character;
            }
            foreach (int c in comments) part[c] = lines[c];
            comments.Clear();
            part[i] = lines[i];
            last = part;
        }
        foreach (int c in comments) (last ?? character)[c] = lines[c];

        var profile = SimcProfile.Parse(string.Join('\n', character));
        var fight = keys.Contains(Dungeon) ? DungeonProfile.Parse(string.Join('\n', dungeon)) : null;
        T Read<T>(string key, T missing, Func<string, T> read)
        {
            if (!values.TryGetValue(key, out var v)) return missing;
            try
            {
                return read(v.Value);
            }
            catch (FormatException e)
            {
                throw Error(v.Line, v.Text, e.Message);
            }
        }
        double targetError = Read(TargetError, 0.0, NonNegative);
        var settings = new SimSettings(
            Read(Iterations, targetError > 0 ? DefaultTargetErrorIterations : DefaultIterations, v => Integer(v, min: 1)),
            fight?.TimeLimitSeconds ?? Read(Duration, DefaultDurationSeconds, Seconds),
            fight != null ? 1 : Read(Targets, 1, v => Integer(v, min: 1)),
            Read(Seed, 1, v => Integer(v, min: int.MinValue)),
            Read<int?>(Threads, null, v => Integer(v, min: 1)),
            Read(LengthVariance, 0.0, NonNegative),
            Read(HealthFollowsTime, true, Bool),
            Read(StartingSpirit, 0.0, NonNegative),
            Read(Boss, true, Bool),
            fight,
            Read(ReactionDelays, true, Bool),
            Read(ProcReaction, SimSettings.DefaultProcReactionSeconds, NonNegative),
            targetError,
            Read(Deaths, true, Bool),
            ReadParty(party),
            Read(IncomingDamage, false, Bool),
            Read(EnemyDifficulty, FightOptions.DefaultEnemyDifficulty, Difficulty),
            Read(ExternalHealingInterval, ExternalHealing.DefaultInterval, Seconds),
            ReadPattern(Read, ReadHits(hits)));
        var role = GameHeroData.ByName(profile.Build.Hero)?.Role;
        if (checkHeroRole && settings.IncomingDamage && role == Role.Dps)
        {
            var line = values[IncomingDamage];
            throw Error(line.Line, line.Text, IncomingDamageDpsProblem);
        }
        if (checkHeroRole && role == Role.Dps && hits.Count > 0) throw Error(hits[0].Line, hits[0].Text, IncomingHitDpsProblem);
        return new SimProfile(profile, settings, keys);
    }

    private static DamagePattern? ReadPattern(Func<string, double, Func<string, double>, double> read, IReadOnlyList<IncomingHitKind>? hits)
    {
        DamagePattern? pattern = hits == null ? null : DamagePattern.Default with { Hits = hits };
        foreach (var setting in PatternSettings)
        {
            double given = read(setting.Key, double.NaN, setting.Read);
            if (!double.IsNaN(given)) pattern = setting.With(pattern ?? DamagePattern.Default, given);
        }
        return pattern;
    }

    private static IEnumerable<(string Key, Func<DamagePattern, double> Get, Func<DamagePattern, double, DamagePattern> With, Func<string, double> Read)>
        GivenPatternSettings(SimSettings settings) =>
        settings.Pattern is { } pattern ? PatternSettings.Where(s => s.Get(pattern) != s.Get(DamagePattern.Default)) : [];

    private static IReadOnlyList<IncomingHitKind>? ReadHits(List<(int Line, string Text, string Value)> lines)
    {
        if (lines.Count == 0) return null;
        var kinds = new List<IncomingHitKind>();
        bool none = false;
        foreach (var (line, text, value) in lines)
        {
            try
            {
                if (value == IncomingHitLine.None) none = true;
                else kinds.Add(IncomingHitLine.Parse(value));
                if (none && kinds.Count > 0) throw new FormatException($"'{IncomingHitLine.None}' is a pattern of no hit and has no other kinds");
            }
            catch (FormatException e)
            {
                throw Error(line, text, e.Message);
            }
        }
        return kinds;
    }

    private sealed record PartyBlock(int Line, string Text, string Value, List<(int Line, string Text, string Key, string Value)> Lines);

    public const string MemberKeyProblem = "a party member's key goes under its party_member line";

    public const string HeroLineAfterPartyProblem = "the hero's lines go above the first party_member line";

    private static IReadOnlyList<PartyMemberLine>? ReadParty(List<PartyBlock> blocks)
    {
        if (blocks.Count == 0) return null;
        var members = new List<PartyMemberLine>();
        bool none = false;
        foreach (var block in blocks)
        {
            try
            {
                if (block.Value == PartyMemberLine.None)
                {
                    none = true;
                    if (block.Lines.Count > 0) throw Error(block.Lines[0].Line, block.Lines[0].Text, $"'{PartyMemberLine.None}' is a party of the hero alone and has no members' keys");
                }
                if (none && (members.Count > 0 || block.Value != PartyMemberLine.None))
                    throw new FormatException($"'{PartyMemberLine.None}' is a party of the hero alone and has no other members");
                if (none) continue;
                var seen = new HashSet<string>();
                var member = PartyMemberLine.ParseHead(block.Value, seen);
                foreach (var (line, text, key, value) in block.Lines)
                {
                    try
                    {
                        member = member.With(key, value, seen);
                    }
                    catch (FormatException e)
                    {
                        throw Error(line, text, e.Message);
                    }
                }
                var shares = block.Lines.LastOrDefault(l => l.Key == PartyMemberLine.DamageTakenKey);
                try
                {
                    members.Add(member.Checked());
                }
                catch (FormatException e) when (shares.Text != null)
                {
                    throw Error(shares.Line, shares.Text, e.Message);
                }
                if (members.Count > PartyMemberLine.MaxMembers) throw new FormatException($"a party has at most {PartyMemberLine.MaxMembers} members besides the hero");
            }
            catch (FormatException e) when (e is not SimcLineException)
            {
                throw Error(block.Line, block.Text, e.Message);
            }
        }
        return members;
    }

    public string Format()
    {
        var s = new StringBuilder(new SimcProfile(Profile.Build, "").Format());
        s.AppendLine();
        s.AppendLine($"{Iterations}={Text(Settings.Iterations)}");
        if (Settings.TargetError > 0) s.AppendLine($"{TargetError}={Text(Settings.TargetError)}");
        if (Settings.DegreeOfParallelism is { } threads) s.AppendLine($"{Threads}={Text(threads)}");
        s.AppendLine($"{Seed}={Text(Settings.FirstSeed)}");
        if (Settings.Dungeon == null)
        {
            s.AppendLine($"{Duration}={Text(Settings.DurationSeconds)}");
            s.AppendLine($"{Targets}={Text(Settings.TargetCount)}");
        }
        s.AppendLine($"{LengthVariance}={Text(Settings.LengthVariance)}");
        s.AppendLine($"{HealthFollowsTime}={Text(Settings.HealthFollowsTime)}");
        s.AppendLine($"{Boss}={Text(Settings.Boss)}");
        s.AppendLine($"{StartingSpirit}={Text(Settings.StartingSpirit)}");
        s.AppendLine($"{ReactionDelays}={Text(Settings.ReactionDelays)}");
        s.AppendLine($"{ProcReaction}={Text(Settings.ProcReactionSeconds)}");
        if (!Settings.Deaths) s.AppendLine($"{Deaths}={Text(Settings.Deaths)}");
        if (Settings.IncomingDamage) s.AppendLine($"{IncomingDamage}={Text(Settings.IncomingDamage)}");
        if (Settings.EnemyDifficulty != FightOptions.DefaultEnemyDifficulty) s.AppendLine($"{EnemyDifficulty}={Text(Settings.EnemyDifficulty)}");
        if (Settings.ExternalHealingInterval != ExternalHealing.DefaultInterval) s.AppendLine($"{ExternalHealingInterval}={Text(Settings.ExternalHealingInterval)}");
        foreach (var setting in GivenPatternSettings(Settings)) s.AppendLine($"{setting.Key}={Text(setting.Get(Settings.Pattern!))}");
        if (Settings.Party is { } members)
        {
            s.AppendLine();
            s.Append(FormatParty(members));
        }
        if (Settings.Pattern?.Hits is { } kinds)
        {
            s.AppendLine();
            if (kinds.Count == 0) s.AppendLine($"{IncomingHit}={IncomingHitLine.None}");
            foreach (var kind in kinds) s.AppendLine(IncomingHitLine.Format(kind));
        }
        if (Settings.Dungeon is { } fight)
        {
            s.AppendLine();
            s.Append(fight.Format());
        }
        if (Profile.ActionList.Length > 0)
        {
            s.AppendLine();
            s.Append(Profile.ActionList);
        }
        return s.ToString();
    }

    public static IReadOnlyList<SimProfileProblem> Problems(string text)
    {
        string[] textLines = text.Split('\n');
        string[] lines = [.. textLines];
        bool standIn = !HasHeroLines(lines);
        string heroLine = standIn ? $"{AplNames.Slug(BuildHeroes.Names[0])}=\"\"\n" : "";
        int offset = standIn ? 1 : 0;
        var problems = new List<SimProfileProblem>();
        while (true)
        {
            try
            {
                Parse(heroLine + string.Join('\n', lines), checkHeroRole: !standIn);
                return problems;
            }
            catch (SimcLineException e)
            {
                problems.Add(new SimProfileProblem(e.Line - offset, e.Problem));
                if (e.Problem == SimcProfile.NoHeroProblem) return problems;
                lines[e.Line - offset - 1] = "";
            }
            catch (FormatException e)
            {
                if (!problems.Any(p => p.Line is { } line && IsDungeonLine(textLines[line - 1]))) problems.Add(new SimProfileProblem(null, e.Message));
                if (!lines.Any(IsDungeonLine)) return problems;
                lines = lines.Select(l => IsDungeonLine(l) ? "" : l).ToArray();
            }
        }
    }

    public static string KeyOf(string line) => line.IndexOf('=') is > 0 and var eq ? line[..eq].Trim().TrimEnd('+') : "";

    public static bool IsCharacterLine(string line)
    {
        string trimmed = line.Trim();
        string key = KeyOf(trimmed);
        return trimmed.Length > 0 && !trimmed.StartsWith('#') && !SimcProfile.IsActionLine(trimmed) && !IsSettingKey(key) && !IsDungeonKey(key) && key != Party
            && key != IncomingHit;
    }

    public static string FormatParty(IReadOnlyList<PartyMemberLine> members) =>
        members.Count == 0 ? $"{Party}={PartyMemberLine.None}\n" : string.Join("\n", members.Select(m => m.Format()));

    private static bool HasHeroLines(IEnumerable<string> lines)
    {
        bool party = false;
        foreach (string line in lines)
        {
            string key = KeyOf(line.Trim());
            if (key == Party) party = true;
            else if (IsCharacterLine(line) && !(party && PartyMemberLine.Keys.Contains(key)) && !PartyMemberLine.MemberOnlyKeys.Contains(key)) return true;
        }
        return false;
    }

    public static bool IsPartyLine(string line) => KeyOf(line.Trim()) == Party;

    public static bool IsIncomingHitLine(string line) => KeyOf(line.Trim()) == IncomingHit;

    public static bool IsDungeonLine(string line) => IsDungeonKey(KeyOf(line.Trim()));

    private static bool IsDungeonKey(string key) => DungeonProfile.Keys.Contains(key) || key.StartsWith(DungeonProfile.PullPrefix, StringComparison.Ordinal);

    private static bool IsSettingKey(string key) => SettingNames.Contains(key);

    private static HashSet<string> AllKeys(SimSettings settings)
    {
        HashSet<string> keys = [Iterations, Seed, LengthVariance, HealthFollowsTime, Boss, StartingSpirit, ReactionDelays, ProcReaction];
        if (settings.DegreeOfParallelism != null) keys.Add(Threads);
        if (settings.TargetError > 0) keys.Add(TargetError);
        if (!settings.Deaths) keys.Add(Deaths);
        if (settings.IncomingDamage) keys.Add(IncomingDamage);
        foreach (var setting in GivenPatternSettings(settings)) keys.Add(setting.Key);
        if (settings.EnemyDifficulty != FightOptions.DefaultEnemyDifficulty) keys.Add(EnemyDifficulty);
        if (settings.ExternalHealingInterval != ExternalHealing.DefaultInterval) keys.Add(ExternalHealingInterval);
        if (settings.Party != null) keys.Add(Party);
        if (settings.Pattern?.Hits != null) keys.Add(IncomingHit);
        if (settings.Dungeon != null) keys.Add(Dungeon);
        else keys.UnionWith([Duration, Targets]);
        return keys;
    }

    private static SimcLineException Error(int lineNumber, string line, string problem) =>
        new("Profile", lineNumber, line, problem);

    private static int Integer(string value, int min) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) && n >= min
            ? n
            : throw new FormatException(min == int.MinValue ? $"'{value}' is not a whole number" : $"'{value}' is not a whole number of at least {min}");

    private static double Number(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n)
            ? n
            : throw new FormatException($"'{value}' is not a number");

    private static double Seconds(string value) => Number(value) is > 0 and var s ? s : throw new FormatException($"'{value}' is not a number of seconds above 0");

    private static double NonNegative(string value) => Number(value) is >= 0 and var n ? n : throw new FormatException($"'{value}' is below 0");

    private static double Spread(string value) => Number(value) is >= 0 and <= 2 and var n ? n : throw new FormatException($"'{value}' is not a spread from 0 to 2");

    private static int Difficulty(string value) =>
        Integer(value, min: 1) is var n && DifficultyScaling.WithDifficulty(n) != null
            ? n
            : throw new FormatException($"'{value}' is no difficulty of the game data ({string.Join(", ", DifficultyScaling.Levels.Select(l => l.Difficulty))})");

    private static bool Bool(string value) => value switch
    {
        "true" => true,
        "false" => false,
        _ => throw new FormatException($"'{value}' is not true or false"),
    };

    private static string Text(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(bool value) => value ? "true" : "false";
}
