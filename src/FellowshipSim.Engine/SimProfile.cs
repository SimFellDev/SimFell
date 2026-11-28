using System.Globalization;
using System.Text;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Engine;

/// <summary>
/// A sim's whole <c>.simc</c> profile: the character's lines and action list (<see cref="SimcProfile"/>), the sim's
/// settings, and the dungeon of a dungeon fight (<see cref="DungeonProfile"/>'s lines). The lines are in any order. The
/// last line of a setting is the setting, so a line added at the end replaces the profile's. A <c>dungeon=</c> line starts
/// a dungeon, and the profile's dungeon is the last one. <see cref="Format"/> writes the character's lines, the settings,
/// the dungeon, then the action list.
/// <code>
/// rime="sww"
/// primary_stat=161
/// ...
/// iterations=1000
/// target_error=0.1
/// threads=8
/// seed=1
/// duration=300
/// targets=1
/// length_variance=0.2
/// health_follows_time=true
/// boss=true
/// starting_spirit=0
/// reaction_delays=true
/// proc_reaction=0.3
/// deaths=false
/// incoming_damage=true
///
/// actions+=/frost_bolt
/// </code>
/// A dungeon fight has the dungeon's lines (<c>dungeon=</c>, <c>difficulty=</c>, <c>time_limit=</c>
/// and <c>pull.X=</c>) in place of <c>duration</c> and <c>targets</c>: its time limit is each fight's length, and its pulls
/// set the enemies. <see cref="SettingKeys"/> are the setting keys the text has, <c>dungeon</c> for the dungeon's lines; a
/// setting the text does not have is <see cref="SimSettings"/>'s default, and the iterations and duration are
/// <see cref="DefaultIterations"/> and <see cref="DefaultDurationSeconds"/>. <c>party_member=</c> lines (<see cref="Party"/>)
/// name the party's members besides the hero, and <see cref="Format"/> writes them after the settings. <c>incoming_hit=</c>
/// lines (<see cref="IncomingHit"/>) are the damage pattern's kinds, and <see cref="Format"/> writes them after the party's. A <c>target_error</c> (percent of the mean
/// DPS, or of external healing required in a tank's sim with incoming damage) above 0 ends the sim at that margin of error; <c>iterations</c> is then the most fights, and
/// <see cref="DefaultTargetErrorIterations"/> without the line.
/// </summary>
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

    /// <summary>
    /// The setting of <see cref="SimSettings.IncomingDamage"/>, for a hero with role <see cref="Core.Domain.Role.Tank"/> or
    /// <see cref="Core.Domain.Role.Healer"/>: <c>true</c> with a hero of role <see cref="Core.Domain.Role.Dps"/> is a problem.
    /// </summary>
    public const string IncomingDamage = "incoming_damage";

    /// <summary>The setting of <see cref="SimSettings.EnemyDifficulty"/>: the game's difficulty number of a training fight's damage pattern.</summary>
    public const string EnemyDifficulty = "enemy_difficulty";

    /// <summary>
    /// The setting of <see cref="SimSettings.ExternalHealingInterval"/>: the seconds from a hit to its restore in a tank's sim
    /// with <see cref="IncomingDamage"/>, <see cref="ExternalHealing.DefaultInterval"/> without the line.
    /// </summary>
    public const string ExternalHealingInterval = "external_healing_interval";

    /// <summary>The settings of the damage pattern (<see cref="DamagePattern"/>): each hit's spread, each interval's spread, and the amounts' multiplier.</summary>
    public const string DamageSpread = "damage_spread", DamageIntervalSpread = "damage_interval_spread", DamageScale = "damage_scale";

    /// <summary>
    /// The key of a damage pattern kind's line (<see cref="IncomingHitLine"/>): a family of lines beside the settings, in any
    /// order among them, as <see cref="Party"/> is. Each line adds a kind, and <c>incoming_hit=none</c> is a pattern of no
    /// hit. A profile with none has the built-in default list (<see cref="DamagePattern.DefaultHits"/>).
    /// </summary>
    public const string IncomingHit = "incoming_hit";

    /// <summary>The problem of an <c>incoming_hit</c> line in a sim of a hero with role DPS.</summary>
    public const string IncomingHitDpsProblem = "incoming_hit is for a hero with role tank or healer";

    /// <summary>The key in <see cref="SettingKeys"/> of the dungeon's lines.</summary>
    public const string Dungeon = "dungeon";

    /// <summary>
    /// The key of a party member's line (<see cref="PartyMemberLine"/>): a third family of lines beside the settings and the
    /// dungeon's, in any order among them. Each line adds a member besides the hero, and <c>party_member=none</c> is a party of
    /// the hero alone. A profile with none has <see cref="SimSettings.Party"/> null.
    /// </summary>
    public const string Party = "party_member";

    /// <summary>The keys of a <see cref="Party"/> line after the member's name.</summary>
    public static IReadOnlyList<string> PartyKeys { get; } =
        [PartyMemberLine.RoleKey, PartyMemberLine.HeroKey, PartyMemberLine.StaminaKey, PartyMemberLine.ArmorKey, PartyMemberLine.DamageTakenKey,
         PartyMemberLine.SustainKey];

    /// <summary>Fights of a profile with no <c>iterations</c> line.</summary>
    public const int DefaultIterations = 1000;

    /// <summary>Most fights of a profile with a <c>target_error</c> line and no <c>iterations</c> line, as SimulationCraft's.</summary>
    public const int DefaultTargetErrorIterations = 1_000_000;

    /// <summary>Length of each training dummy fight of a profile with no <c>duration</c> line, in seconds.</summary>
    public const double DefaultDurationSeconds = 300;

    /// <summary>The damage pattern's settings: each key, its value and its reader.</summary>
    // Before SettingNames, whose initializer reads it.
    private static readonly (string Key, Func<DamagePattern, double> Get, Func<DamagePattern, double, DamagePattern> With, Func<string, double> Read)[] PatternSettings =
    [
        (DamageSpread, p => p.Spread, (p, v) => p with { Spread = v }, Spread),
        (DamageIntervalSpread, p => p.IntervalSpread, (p, v) => p with { IntervalSpread = v }, Spread),
        (DamageScale, p => p.Scale, (p, v) => p with { Scale = v }, NonNegative),
    ];

    /// <summary>The keys of the damage pattern's settings (<see cref="SimSettings.Pattern"/>).</summary>
    public static IReadOnlyList<string> PatternSettingNames { get; } = [.. PatternSettings.Select(s => s.Key)];

    /// <summary>Every setting's key.</summary>
    public static IReadOnlyList<string> SettingNames { get; } =
        [Iterations, TargetError, Threads, Seed, Duration, Targets, LengthVariance, HealthFollowsTime, Boss, StartingSpirit, ReactionDelays, ProcReaction, Deaths, IncomingDamage, EnemyDifficulty,
         ExternalHealingInterval, .. PatternSettingNames];

    /// <summary>The settings that are <c>true</c> or <c>false</c>.</summary>
    public static IReadOnlyList<string> BoolSettingNames { get; } = [HealthFollowsTime, Boss, ReactionDelays, Deaths, IncomingDamage];

    /// <summary>The problem of <c>incoming_damage=true</c> with a hero of role <see cref="Core.Domain.Role.Dps"/>.</summary>
    public const string IncomingDamageDpsProblem = "incoming_damage is for a hero with role tank or healer";

    /// <summary>A profile with every setting of <paramref name="settings"/>.</summary>
    public SimProfile(SimcProfile profile, SimSettings settings) : this(profile, settings, AllKeys(settings))
    {
    }

    public static SimProfile Load(string path) => Parse(File.ReadAllText(path));

    /// <summary>
    /// The profile of the character <paramref name="profile"/> in the fight of a whole-fight file's UTF-8 JSON, played by the
    /// player with actor ID <paramref name="playerId"/>: <paramref name="settings"/> with the dungeon of
    /// <see cref="DungeonReader.FromFight"/>, the <see cref="PartyReader"/> lines of the other players, and the
    /// <see cref="PatternReader"/> lines of the party's hits taken for a hero of role tank or healer, with the spreads and scale
    /// of <paramref name="settings"/>.
    /// </summary>
    public static SimProfile FromFight(SimcProfile profile, SimSettings settings, ReadOnlyMemory<byte> wholeFight, int playerId)
    {
        using var document = WholeFight.ToDungeonFight(wholeFight);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var party = PartyReader.FromFight(wholeFight, playerId);
        // The pattern's lines are a tank's or a healer's: a DPS hero's sim has no incoming damage.
        var pattern = GameHeroData.ByName(profile.Build.Hero)?.Role is Role.Tank or Role.Healer
            ? (settings.Pattern ?? DamagePattern.Default) with { Hits = PatternReader.FromFight(wholeFight, playerId) }
            : settings.Pattern;
        return new SimProfile(profile, settings with { Dungeon = dungeon, DurationSeconds = dungeon.TimeLimitSeconds, TargetCount = 1, Party = party, Pattern = pattern });
    }

    /// <summary>The profile <paramref name="text"/> writes; a <see cref="FormatException"/> names the line at fault.</summary>
    public static SimProfile Parse(string text) => Parse(text, checkHeroRole: true);

    // A text of settings alone has a stand-in hero in Problems, so the role of its hero gives no problem.
    private static SimProfile Parse(string text, bool checkHeroRole)
    {
        string[] lines = text.Split('\n');
        // Each part keeps every line number: a line of another part is blank in it.
        var character = new string[lines.Length];
        var dungeon = new string[lines.Length];
        Array.Fill(character, "");
        Array.Fill(dungeon, "");
        var keys = new HashSet<string>();
        var values = new Dictionary<string, (int Line, string Text, string Value)>();
        var party = new List<(int Line, string Text, string Value)>();
        var hits = new List<(int Line, string Text, string Value)>();
        // A comment goes with the line right under it. Comments with a blank line under them, or after the last line, go
        // with the line above them.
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
                // Each line adds a member.
                keys.Add(Party);
                party.Add((i + 1, line, line[(eq + 1)..].Trim()));
                comments.Clear();
                continue;
            }
            if (key == IncomingHit)
            {
                // Each line adds a kind.
                keys.Add(IncomingHit);
                hits.Add((i + 1, line, line[(eq + 1)..].Trim()));
                comments.Clear();
                continue;
            }
            if (IsDungeonKey(key))
            {
                // A dungeon= line starts a dungeon, which replaces the one before.
                if (key == Dungeon) Array.Fill(dungeon, "");
                keys.Add(Dungeon);
                part = dungeon;
            }
            else if (IsSettingKey(key))
            {
                // The last line of a setting is the setting.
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

    // The damage pattern of the profile's pattern settings and incoming_hit lines; null with neither.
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

    // The pattern settings whose value differs from the default's.
    private static IEnumerable<(string Key, Func<DamagePattern, double> Get, Func<DamagePattern, double, DamagePattern> With, Func<string, double> Read)>
        GivenPatternSettings(SimSettings settings) =>
        settings.Pattern is { } pattern ? PatternSettings.Where(s => s.Get(pattern) != s.Get(DamagePattern.Default)) : [];

    // The kinds of the profile's incoming_hit lines; null with no line, and none for the line incoming_hit=none.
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

    // The members of the profile's party_member lines; null with no line, and none for the line party_member=none.
    private static IReadOnlyList<PartyMemberLine>? ReadParty(List<(int Line, string Text, string Value)> lines)
    {
        if (lines.Count == 0) return null;
        var members = new List<PartyMemberLine>();
        bool none = false;
        foreach (var (line, text, value) in lines)
        {
            try
            {
                if (value == PartyMemberLine.None) none = true;
                else members.Add(PartyMemberLine.Parse(value));
                if (none && members.Count > 0) throw new FormatException($"'{PartyMemberLine.None}' is a party of the hero alone and has no other members");
                if (members.Count > PartyMemberLine.MaxMembers) throw new FormatException($"a party has at most {PartyMemberLine.MaxMembers} members besides the hero");
            }
            catch (FormatException e)
            {
                throw Error(line, text, e.Message);
            }
        }
        return members;
    }

    /// <summary>
    /// The profile's text: the character's lines, the settings, the dungeon's lines, then the action list.
    /// <see cref="Parse"/> reads it back to the same profile.
    /// </summary>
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
            if (members.Count == 0) s.AppendLine($"{Party}={PartyMemberLine.None}");
            foreach (var member in members) s.AppendLine(member.Format());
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

    /// <summary>
    /// Every problem of <paramref name="text"/>, from <see cref="Parse"/>: a line at fault is blanked and the text read again,
    /// so each bad line has its problem. A text of settings or a dungeon alone has no character, and needs no hero line.
    /// </summary>
    public static IReadOnlyList<SimProfileProblem> Problems(string text)
    {
        string[] textLines = text.Split('\n');
        string[] lines = [.. textLines];
        string heroLine = lines.Any(IsCharacterLine) ? "" : $"\n{AplNames.Slug(BuildHeroes.Names[0])}=\"\"";
        var problems = new List<SimProfileProblem>();
        while (true)
        {
            try
            {
                Parse(string.Join('\n', lines) + heroLine, checkHeroRole: heroLine.Length == 0);
                return problems;
            }
            catch (SimcLineException e)
            {
                problems.Add(new SimProfileProblem(e.Line, e.Problem));
                // Without the hero, every character line has this problem.
                if (e.Problem == SimcProfile.NoHeroProblem) return problems;
                lines[e.Line - 1] = "";
            }
            catch (FormatException e)
            {
                // A problem of the whole dungeon: the settings are still to read. A dungeon with a bad line blanked can
                // lack what that line had, so this problem counts only with every dungeon line read.
                if (!problems.Any(p => p.Line is { } line && IsDungeonLine(textLines[line - 1]))) problems.Add(new SimProfileProblem(null, e.Message));
                if (!lines.Any(IsDungeonLine)) return problems;
                lines = lines.Select(l => IsDungeonLine(l) ? "" : l).ToArray();
            }
        }
    }

    /// <summary>The trimmed <paramref name="line"/>'s key, without a <c>+</c> before its <c>=</c>; empty for a line with no <c>=</c>.</summary>
    public static string KeyOf(string line) => line.IndexOf('=') is > 0 and var eq ? line[..eq].Trim().TrimEnd('+') : "";

    /// <summary>True for a line of the character: no blank line, comment, action line, setting or dungeon line.</summary>
    public static bool IsCharacterLine(string line)
    {
        string trimmed = line.Trim();
        string key = KeyOf(trimmed);
        return trimmed.Length > 0 && !trimmed.StartsWith('#') && !SimcProfile.IsActionLine(trimmed) && !IsSettingKey(key) && !IsDungeonKey(key) && key != Party
            && key != IncomingHit;
    }

    /// <summary>True for a party member's line.</summary>
    public static bool IsPartyLine(string line) => KeyOf(line.Trim()) == Party;

    /// <summary>True for a damage pattern kind's line.</summary>
    public static bool IsIncomingHitLine(string line) => KeyOf(line.Trim()) == IncomingHit;

    /// <summary>True for a line of the dungeon.</summary>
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

    // A spread of 2 or less: a roll of 1 ± spread / 2 is never below 0.
    private static double Spread(string value) => Number(value) is >= 0 and <= 2 and var n ? n : throw new FormatException($"'{value}' is not a spread from 0 to 2");

    // The game's difficulty number of a difficulty the game data has.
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
