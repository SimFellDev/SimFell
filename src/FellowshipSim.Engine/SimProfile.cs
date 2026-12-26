using System.Globalization;
using System.Text;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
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
    public const string MaxLegendaries = "max_legendaries";

    public const string DropTempers = "drop_tempers";

    public const string MostDropTempers = "max";

    public const string IncomingDamage = "incoming_damage";

    public const string EnemyDifficulty = "enemy_difficulty";


    public const string DamageSpread = "damage_spread", DamageIntervalSpread = "damage_interval_spread", DamageScale = "damage_scale";

    public const string IncomingHit = "incoming_hit";

    public const string IncomingHitDpsProblem = "incoming_hit is for a hero with role tank or healer";

    public const string Dungeon = "dungeon";

    public const string Party = "party_member";

    public const string Composition = "party_composition";

    public const string Override = "override";

    public const string Copy = "copy";

    public const string CopyInOneProfileProblem = "this text is one profile, and a copy= line starts another";

    public const string SecondHeroLineProblem = "a file has one hero line; copy=<name> starts another profile";

    public const int DefaultIterations = 1000;

    public const int DefaultTargetErrorIterations = 1_000_000;

    public const double DefaultDurationSeconds = 300;

    private static readonly PatternSetting[] PatternSettings =
    [
        new(DamageSpread, p => p.Spread, (p, v) => p with { Spread = v }, Spread),
        new(DamageIntervalSpread, p => p.IntervalSpread, (p, v) => p with { IntervalSpread = v }, Spread),
        new(DamageScale, p => p.Scale, (p, v) => p with { Scale = v }, NonNegative),
    ];

    public static IReadOnlyList<string> PatternSettingNames { get; } = [.. PatternSettings.Select(s => s.Key)];

    public static IReadOnlyList<string> SettingNames { get; } =
        [Iterations, TargetError, Threads, Seed, Duration, Targets, LengthVariance, HealthFollowsTime, Boss, StartingSpirit, ReactionDelays, ProcReaction, Deaths, IncomingDamage, EnemyDifficulty,
         Composition, MaxLegendaries, DropTempers, .. PatternSettingNames];

    public static IReadOnlyList<string> BoolSettingNames { get; } = [HealthFollowsTime, Boss, ReactionDelays, Deaths, IncomingDamage];

    public SimProfile(SimcProfile profile, SimSettings settings) : this(profile, settings, AllKeys(settings))
    {
    }

    public static SimProfile Load(string path) => Parse(File.ReadAllText(path));

    public static SimProfile FromFight(SimcProfile profile, SimSettings settings, ReadOnlyMemory<byte> wholeFight, int playerId)
    {
        using var document = WholeFight.ToDungeonFight(wholeFight);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var party = PartyReader.FromFight(wholeFight, playerId);
        if (party.Count != PartyMemberLine.Members) throw new FormatException(PartyMemberLine.CountProblem);
        var pattern = GameHeroData.ByName(profile.Build.Hero)?.Role is Role.Tank or Role.Healer
            ? (settings.Pattern ?? DamagePattern.Default) with { Hits = PatternReader.FromFight(wholeFight, playerId) }
            : settings.Pattern;
        return new SimProfile(profile, settings with { Dungeon = dungeon, DurationSeconds = dungeon.TimeLimitSeconds, TargetCount = 1, Party = party, Pattern = pattern });
    }

    public static SimProfile Parse(string text) => Parse(text, hasHeroLine: true);

    private static SimProfile Parse(string text, bool hasHeroLine)
    {
        var lines = text.Split('\n');
        var character = new string[lines.Length];
        var dungeon = new string[lines.Length];
        Array.Fill(character, "");
        Array.Fill(dungeon, "");
        var keys = new HashSet<string>();
        var values = new Dictionary<string, SettingLine>();
        var party = new List<PartyBlock>();
        var hits = new List<SettingLine>();
        var overrideLines = new List<SettingLine>();
        var comments = new List<int>();
        string[]? last = null;
        bool? hasHero = null;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
            {
                if (last != null)
                {
                    foreach (var comment in comments) last[comment] = lines[comment];
                    comments.Clear();
                }
                continue;
            }
            if (line.StartsWith('#'))
            {
                comments.Add(i);
                continue;
            }
            var assignAt = line.IndexOf('=');
            var key = assignAt > 0 ? line[..assignAt].Trim().TrimEnd('+') : "";
            if (key == Copy) throw Error(i + 1, line, CopyInOneProfileProblem);
            string[] part;
            if (key == Party)
            {
                keys.Add(Party);
                party.Add(new PartyBlock(i + 1, line, line[(assignAt + 1)..].Trim(), []));
                comments.Clear();
                continue;
            }
            if (party.Count > 0 && PartyMemberLine.Keys.Contains(key))
            {
                party[^1].Lines.Add(new MemberKeyLine(i + 1, line, key, line[(assignAt + 1)..].Trim()));
                comments.Clear();
                continue;
            }
            if (party.Count == 0 && PartyMemberLine.MemberOnlyKeys.Contains(key)) throw Error(i + 1, line, MemberKeyProblem);
            if (party.Count > 0 && IsCharacterLine(line)) throw Error(i + 1, line, HeroLineAfterPartyProblem);
            if (key == IncomingHit)
            {
                keys.Add(IncomingHit);
                hits.Add(new SettingLine(i + 1, line, line[(assignAt + 1)..].Trim()));
                comments.Clear();
                continue;
            }
            if (EngineOverrideLine.IsKey(line))
            {
                keys.Add(Override);
                overrideLines.Add(new SettingLine(i + 1, line, line[(assignAt + 1)..].Trim()));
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
                values[key] = new SettingLine(i + 1, line, line[(assignAt + 1)..].Trim());
                comments.Clear();
                continue;
            }
            else
            {
                if (IsCharacterLine(line))
                {
                    var namesHero = SimcProfile.HeroOf(key) != null;
                    if (hasHero == true && namesHero) throw Error(i + 1, line, SecondHeroLineProblem);
                    hasHero ??= namesHero;
                }
                part = character;
            }
            foreach (var comment in comments) part[comment] = lines[comment];
            comments.Clear();
            part[i] = lines[i];
            last = part;
        }
        foreach (var comment in comments) (last ?? character)[comment] = lines[comment];

        var profile = SimcProfile.Parse(string.Join('\n', character));
        var fight = keys.Contains(Dungeon) ? DungeonProfile.Parse(string.Join('\n', dungeon)) : null;
        T Read<T>(string key, T missing, Func<string, T> read)
        {
            if (!values.TryGetValue(key, out var setting)) return missing;
            try
            {
                return read(setting.Value);
            }
            catch (FormatException exception)
            {
                throw Error(setting.Line, setting.Text, exception.Message);
            }
        }
        var targetError = Read(TargetError, 0.0, NonNegative);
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
            Read(IncomingDamage, true, Bool),
            Read(EnemyDifficulty, FightOptions.DefaultEnemyDifficulty, Difficulty),
            ReadPattern(Read, ReadHits(hits)),
            Read(Composition, (PartyComposition?)null, PartyCompositionLine.Parse),
            Read(MaxLegendaries, SimSettings.DefaultMaxLegendaries, v => Integer(v, min: 1)),
            Read<int?>(DropTempers, null, v => v == MostDropTempers ? null : Integer(v, min: 0)),
            ReadOverrides(overrideLines));
        var role = GameHeroData.ByName(profile.Build.Hero)?.Role;
        if (hasHeroLine && role == Role.Dps && hits.Count > 0) throw Error(hits[0].Line, hits[0].Text, IncomingHitDpsProblem);
        if (settings.Party is { } members && members.Count != PartyMemberLine.Members) throw Error(party[^1].Line, party[^1].Text, PartyMemberLine.CountProblem);
        if (settings.Party != null && values.TryGetValue(Composition, out var given))
        {
            var others = settings.Composition ?? StandardParty.OthersOf(role ?? Role.Dps);
            var listed = settings.OthersFor(role ?? Role.Dps);
            if (others != listed)
                throw Error(given.Line, given.Text, $"{Composition} is {PartyCompositionLine.Format(others)}, and the {Party} lines are {PartyCompositionLine.Format(listed)}");
        }
        if (profile.Build.LegendariesWorn() is var worn && worn > settings.MaxLegendaries)
        {
            var at = Array.FindLastIndex(character, l => WearsLegendary(profile.Build, KeyOf(l.Trim())));
            throw Error(at + 1, character[at].Trim(), $"{TooManyLegendariesProblem}: the build has {worn}, and {MaxLegendaries} is {settings.MaxLegendaries}");
        }
        if (hasHeroLine && settings.Overrides is { } overrides) CheckOverrides(profile.Build, overrides, overrideLines);
        return new SimProfile(profile, settings, keys);
    }

    public const string TooManyLegendariesProblem = "too many Legendaries";

    private static bool WearsLegendary(CharacterBuild build, string key) =>
        key == SimcProfile.LegendaryKey || build.Gear.Any(p => GearSlots.Key(p.Slot) == key && GearItem.Find(build.Hero, p.ItemId) is { Legendary: true });

    private static DamagePattern? ReadPattern(Func<string, double, Func<string, double>, double> read, IReadOnlyList<IncomingHitKind>? hits)
    {
        var pattern = hits == null ? null : DamagePattern.Default with { Hits = hits };
        foreach (var setting in PatternSettings)
        {
            var given = read(setting.Key, double.NaN, setting.Read);
            if (!double.IsNaN(given)) pattern = setting.With(pattern ?? DamagePattern.Default, given);
        }
        return pattern;
    }

    private static IEnumerable<PatternSetting>
        GivenPatternSettings(SimSettings settings) =>
        settings.Pattern is { } pattern ? PatternSettings.Where(s => s.Get(pattern) != s.Get(DamagePattern.Default)) : [];

    private static IReadOnlyList<IncomingHitKind>? ReadHits(List<SettingLine> lines)
    {
        if (lines.Count == 0) return null;
        var kinds = new List<IncomingHitKind>();
        var none = false;
        foreach (var (line, text, value) in lines)
        {
            try
            {
                if (value == IncomingHitLine.None) none = true;
                else kinds.Add(IncomingHitLine.Parse(value));
                if (none && kinds.Count > 0) throw new FormatException($"'{IncomingHitLine.None}' is a pattern of no hit and has no other kinds");
            }
            catch (FormatException exception)
            {
                throw Error(line, text, exception.Message);
            }
        }
        return kinds;
    }

    private static IReadOnlyList<EngineOverride>? ReadOverrides(List<SettingLine> lines)
    {
        if (lines.Count == 0) return null;
        var entries = new List<EngineOverride>();
        foreach (var (line, text, _) in lines)
        {
            entries.Add(EngineOverrideLine.Read(text, out var problem) ?? throw OverrideError(line, text, problem!));
        }
        return entries;
    }

    private static void CheckOverrides(CharacterBuild build, IReadOnlyList<EngineOverride> overrides, List<SettingLine> lines)
    {
        var check = new OverrideCheck(build, overrides);
        for (var i = 0; i < overrides.Count; i++)
        {
            if (check.Problem(overrides[i]) is { } problem) throw OverrideError(lines[i].Line, lines[i].Text, problem);
        }
    }

    private static SimcLineException OverrideError(int line, string text, OverrideProblem problem) =>
        Error(line, text, problem.Text, EngineOverrideLine.PlaceOf(text, problem.Part));

    private sealed record PartyBlock(int Line, string Text, string Value, List<MemberKeyLine> Lines);

    public const string MemberKeyProblem = "a party member's key goes under its party_member line";

    public const string HeroLineAfterPartyProblem = "the hero's lines go above the first party_member line";

    private static IReadOnlyList<PartyMemberLine>? ReadParty(List<PartyBlock> blocks)
    {
        if (blocks.Count == 0) return null;
        var members = new List<PartyMemberLine>();
        foreach (var block in blocks)
        {
            try
            {
                var seen = new HashSet<string>();
                var member = PartyMemberLine.ParseHead(block.Value, seen);
                foreach (var (line, text, key, value) in block.Lines)
                {
                    try
                    {
                        member = member.With(key, value, seen);
                    }
                    catch (FormatException exception)
                    {
                        throw Error(line, text, exception.Message);
                    }
                }
                var shares = block.Lines.LastOrDefault(l => l.Key == PartyMemberLine.DamageTakenKey);
                try
                {
                    members.Add(member.Checked());
                }
                catch (FormatException exception) when (shares.Text != null)
                {
                    throw Error(shares.Line, shares.Text, exception.Message);
                }
            }
            catch (FormatException exception) when (exception is not SimcLineException)
            {
                throw Error(block.Line, block.Text, exception.Message);
            }
        }
        return members;
    }

    public string Format()
    {
        var text = new StringBuilder(new SimcProfile(Profile.Build, "").Format());
        text.AppendLine();
        text.AppendLine($"{Iterations}={Text(Settings.Iterations)}");
        if (Settings.TargetError > 0) text.AppendLine($"{TargetError}={Text(Settings.TargetError)}");
        if (Settings.DegreeOfParallelism is { } threads) text.AppendLine($"{Threads}={Text(threads)}");
        text.AppendLine($"{Seed}={Text(Settings.FirstSeed)}");
        if (Settings.Dungeon == null)
        {
            text.AppendLine($"{Duration}={Text(Settings.DurationSeconds)}");
            text.AppendLine($"{Targets}={Text(Settings.TargetCount)}");
        }
        text.AppendLine($"{LengthVariance}={Text(Settings.LengthVariance)}");
        text.AppendLine($"{HealthFollowsTime}={Text(Settings.HealthFollowsTime)}");
        text.AppendLine($"{Boss}={Text(Settings.Boss)}");
        text.AppendLine($"{StartingSpirit}={Text(Settings.StartingSpirit)}");
        text.AppendLine($"{ReactionDelays}={Text(Settings.ReactionDelays)}");
        text.AppendLine($"{ProcReaction}={Text(Settings.ProcReactionSeconds)}");
        if (Settings.MaxLegendaries != SimSettings.DefaultMaxLegendaries) text.AppendLine($"{MaxLegendaries}={Text(Settings.MaxLegendaries)}");
        if (Settings.DropTempers is { } dropTempers) text.AppendLine($"{DropTempers}={Text(dropTempers)}");
        if (!Settings.Deaths) text.AppendLine($"{Deaths}={Text(Settings.Deaths)}");
        if (!Settings.IncomingDamage) text.AppendLine($"{IncomingDamage}={Text(Settings.IncomingDamage)}");
        if (Settings.EnemyDifficulty != FightOptions.DefaultEnemyDifficulty) text.AppendLine($"{EnemyDifficulty}={Text(Settings.EnemyDifficulty)}");
        foreach (var setting in GivenPatternSettings(Settings)) text.AppendLine($"{setting.Key}={Text(setting.Get(Settings.Pattern!))}");
        if (Settings.Party == null && Settings.Composition is { } others) text.AppendLine($"{Composition}={PartyCompositionLine.Format(others)}");
        foreach (var entry in Settings.Overrides ?? []) text.AppendLine(EngineOverrideLine.Format(entry));
        if (Settings.Party is { } members)
        {
            text.AppendLine();
            text.Append(FormatParty(members));
        }
        if (Settings.Pattern?.Hits is { } kinds)
        {
            text.AppendLine();
            if (kinds.Count == 0) text.AppendLine($"{IncomingHit}={IncomingHitLine.None}");
            foreach (var kind in kinds) text.AppendLine(IncomingHitLine.Format(kind));
        }
        if (Settings.Dungeon is { } fight)
        {
            text.AppendLine();
            text.Append(fight.Format());
        }
        if (Profile.ActionList.Length > 0)
        {
            text.AppendLine();
            text.Append(Profile.ActionList);
        }
        return text.ToString();
    }

    public static IReadOnlyList<SimProfileProblem> Problems(string text)
    {
        var textLines = text.Split('\n');
        string[] lines = [.. textLines];
        var standIn = !HasHeroLines(lines);
        var heroLine = standIn ? $"{AplNames.Slug(BuildHeroes.Names[0])}=\"\"\n" : "";
        var offset = standIn ? 1 : 0;
        var problems = new List<SimProfileProblem>();
        while (true)
        {
            try
            {
                Parse(heroLine + string.Join('\n', lines), hasHeroLine: !standIn);
                return problems;
            }
            catch (SimcLineException exception) when (exception.Problem == PartyMemberLine.CountProblem)
            {
                if (!problems.Any(p => p.Line is { } line && IsPartyLine(textLines[line - 1]))) problems.Add(new SimProfileProblem(exception.Line - offset, exception.Problem));
                return problems;
            }
            catch (SimcLineException exception)
            {
                problems.Add(new SimProfileProblem(exception.Line - offset, exception.Problem, exception.At).Indented(textLines[exception.Line - offset - 1]));
                if (exception.Problem == SimcProfile.NoHeroProblem || exception.Problem.StartsWith(TooManyLegendariesProblem, StringComparison.Ordinal)) return problems;
                lines[exception.Line - offset - 1] = "";
            }
            catch (FormatException exception)
            {
                if (!problems.Any(p => p.Line is { } line && IsDungeonLine(textLines[line - 1]))) problems.Add(new SimProfileProblem(null, exception.Message));
                if (!lines.Any(IsDungeonLine)) return problems;
                lines = lines.Select(l => IsDungeonLine(l) ? "" : l).ToArray();
            }
        }
    }

    public static string KeyOf(string line) => line.IndexOf('=') is > 0 and var assignAt ? line[..assignAt].Trim().TrimEnd('+') : "";

    public static string SettingKeyOf(string line) => IsOverrideLine(line) ? Override : KeyOf(line.Trim());

    public static bool IsCharacterLine(string line)
    {
        var trimmed = line.Trim();
        var key = KeyOf(trimmed);
        return trimmed.Length > 0 && !trimmed.StartsWith('#') && !SimcProfile.IsActionLine(trimmed) && !IsSettingKey(key) && !IsDungeonKey(key) && key != Party
            && key != IncomingHit && key != Copy && !EngineOverrideLine.IsKey(trimmed);
    }

    public static string FormatParty(IReadOnlyList<PartyMemberLine> members) => string.Join("\n", members.Select(m => m.Format()));

    private static bool HasHeroLines(IEnumerable<string> lines)
    {
        var party = false;
        foreach (var line in lines)
        {
            var key = KeyOf(line.Trim());
            if (key == Party) party = true;
            else if (IsCharacterLine(line) && !(party && PartyMemberLine.Keys.Contains(key)) && !PartyMemberLine.MemberOnlyKeys.Contains(key)) return true;
        }
        return false;
    }

    public static bool IsPartyLine(string line) => KeyOf(line.Trim()) == Party;

    public static bool IsIncomingHitLine(string line) => KeyOf(line.Trim()) == IncomingHit;

    public static bool IsOverrideLine(string line) => EngineOverrideLine.IsKey(line.Trim());

    public static bool IsCopyLine(string line) => KeyOf(line.Trim()) == Copy;

    public static bool IsDungeonLine(string line) => IsDungeonKey(KeyOf(line.Trim()));

    private static bool IsDungeonKey(string key) => DungeonProfile.Keys.Contains(key) || key.StartsWith(DungeonProfile.PullPrefix, StringComparison.Ordinal);

    private static bool IsSettingKey(string key) => SettingNames.Contains(key);

    private static HashSet<string> AllKeys(SimSettings settings)
    {
        HashSet<string> keys = [Iterations, Seed, LengthVariance, HealthFollowsTime, Boss, StartingSpirit, ReactionDelays, ProcReaction];
        if (settings.DegreeOfParallelism != null) keys.Add(Threads);
        if (settings.TargetError > 0) keys.Add(TargetError);
        if (settings.MaxLegendaries != SimSettings.DefaultMaxLegendaries) keys.Add(MaxLegendaries);
        if (settings.DropTempers != null) keys.Add(DropTempers);
        if (!settings.Deaths) keys.Add(Deaths);
        if (!settings.IncomingDamage) keys.Add(IncomingDamage);
        foreach (var setting in GivenPatternSettings(settings)) keys.Add(setting.Key);
        if (settings.EnemyDifficulty != FightOptions.DefaultEnemyDifficulty) keys.Add(EnemyDifficulty);
        if (settings.Party != null) keys.Add(Party);
        else if (settings.Composition != null) keys.Add(Composition);
        if (settings.Pattern?.Hits != null) keys.Add(IncomingHit);
        if (settings.Overrides is { Count: > 0 }) keys.Add(Override);
        if (settings.Dungeon != null) keys.Add(Dungeon);
        else keys.UnionWith([Duration, Targets]);
        return keys;
    }

    internal static SimcLineException Error(int lineNumber, string line, string problem, LinePlace? at = null) =>
        new("Profile", lineNumber, line, problem, at);

    private static int Integer(string value, int min) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer) && integer >= min
            ? integer
            : throw new FormatException(min == int.MinValue ? $"'{value}' is not a whole number" : $"'{value}' is not a whole number of at least {min}");

    private static double Number(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? number
            : throw new FormatException($"'{value}' is not a number");

    private static double Seconds(string value) => Number(value) is > 0 and var seconds ? seconds : throw new FormatException($"'{value}' is not a number of seconds above 0");

    private static double NonNegative(string value) => Number(value) is >= 0 and var number ? number : throw new FormatException($"'{value}' is below 0");

    private static double Spread(string value) => Number(value) is >= 0 and <= IncomingHitLine.MaxSpread and var spread ? spread : throw new FormatException($"'{value}' is not a spread from 0 to {Text(IncomingHitLine.MaxSpread)}");

    private static int Difficulty(string value) =>
        Integer(value, min: 1) is var difficulty && DifficultyScaling.WithDifficulty(difficulty) != null
            ? difficulty
            : throw new FormatException($"'{value}' is no difficulty of the game data ({string.Join(", ", DifficultyScaling.Levels.Select(l => l.Difficulty))})");

    private static bool Bool(string value) => value switch
    {
        SimcProfile.TrueText => true,
        SimcProfile.FalseText => false,
        _ => throw new FormatException($"'{value}' is not true or false"),
    };

    private static string Text(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(bool value) => value ? SimcProfile.TrueText : SimcProfile.FalseText;

    private readonly record struct PatternSetting(string Key, Func<DamagePattern, double> Get, Func<DamagePattern, double, DamagePattern> With, Func<string, double> Read);

    private readonly record struct SettingLine(int Line, string Text, string Value);

    private readonly record struct MemberKeyLine(int Line, string Text, string Key, string Value);
}
