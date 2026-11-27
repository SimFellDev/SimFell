using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// The enemy accuracy measure of one dungeon (docs/ENEMY_ACCURACY.md): each whole-fight file of the dungeon, named by its
/// <c>dungeonstart</c> event, read on the log's side (<see cref="EnemyLog"/>) and simmed on the sim's side
/// (<see cref="EnemySimRecorder"/>) with the fight's dungeon (<see cref="DungeonReader.FromFight"/>), its party
/// (<see cref="PartyReader.FromFight(ReadOnlyMemory{byte}, int)"/>), <c>incoming_damage=true</c>, <c>deaths=false</c> and
/// the fight's tank as the hero, with its <c>combatantinfo</c> build and its hero's default action list. The fights run
/// one after another, each on at most <see cref="MaxThreads"/> threads.
/// </summary>
public static class EnemyAccuracyMeasure
{
    /// <summary>The fights simmed of each whole-fight file with no <c>ACCURACY_ITERATIONS</c>.</summary>
    public const int DefaultIterations = 200;

    /// <summary>The threads of a fight's sim with no <c>ACCURACY_THREADS</c>.</summary>
    public const int DefaultThreads = 8;

    /// <summary>The most threads of a fight's sim: a run of the measure takes one dungeon's fights at 8 threads at most.</summary>
    public const int MaxThreads = 8;

    /// <summary>
    /// The sim fights a file's samples are kept for: each sim's lists of samples keep one value of every
    /// iterations / <see cref="SampleFights"/> (<see cref="EnemyAbilityTally.Thin"/>), so 200 sim fights keep a tenth.
    /// </summary>
    public const int SampleFights = 20;

    /// <summary>The threads a fight's sim runs on for <paramref name="threads"/> asked: 1 to <see cref="MaxThreads"/>.</summary>
    public static int Threads(int threads) => Math.Clamp(threads, 1, MaxThreads);

    /// <summary>
    /// Measures <paramref name="dungeon"/> over <paramref name="files"/> and writes
    /// <c>&lt;accuracyFolder&gt;/&lt;dungeon&gt;/&lt;label&gt;.txt</c>. Returns the file's path, or null with no dungeon or with
    /// no fight of it, which writes nothing.
    /// </summary>
    public static string? Run(string? dungeon, string label, int iterations, int threads, IEnumerable<string> files, string accuracyFolder,
        Action<string> log) => Run(dungeon, label, iterations, threads, files, accuracyFolder, log, Role.Tank);

    /// <summary>
    /// The measure with the fight's member of <paramref name="heroRole"/> as the hero. <see cref="Role.Tank"/> is the
    /// measure of <c>&lt;label&gt;.txt</c>. Any other role writes <c>&lt;label&gt;.&lt;role&gt;.txt</c> (<c>wp.healer.txt</c>):
    /// the report of that hero's sims, then each fight's tank-hero sim beside its sim of that hero
    /// (<see cref="EnemyHeroComparison"/>), so each fight is simmed twice.
    /// </summary>
    public static string? Run(string? dungeon, string label, int iterations, int threads, IEnumerable<string> files, string accuracyFolder,
        Action<string> log, Role heroRole)
    {
        if (string.IsNullOrWhiteSpace(dungeon)) return null;
        var fights = new List<EnemyAccuracyFight>();
        var tankFights = new List<EnemyAccuracyFight>();
        var leftOut = new List<string>();
        foreach (string path in files)
        {
            byte[] raw = File.ReadAllBytes(path);
            if (!DungeonStart(raw, out string name, out int level) || !name.Equals(dungeon, StringComparison.OrdinalIgnoreCase)) continue;
            string fight = Path.GetFileName(path)[..^".raw.json".Length];
            if (DifficultyScaling.WithDifficulty(level) == null)
            {
                leftOut.Add($"{fight}: dungeonstart level {level} is no difficulty of DifficultyScaling");
                continue;
            }
            log($"{fight}: level {level}");
            try
            {
                var measured = Fight(fight, raw, iterations, Threads(threads), heroRole);
                if (heroRole != Role.Tank) tankFights.Add(Fight(fight, raw, iterations, Threads(threads)));
                fights.Add(measured);
            }
            catch (ArgumentException e)
            {
                leftOut.Add($"{fight}: {e.Message}");
            }
        }
        foreach (string fight in leftOut) log($"left out: {fight}");
        if (fights.Count == 0) return null;

        string text = EnemyAccuracyReport.Format(dungeon, label, iterations, Threads(threads), fights, leftOut, heroRole);
        if (heroRole != Role.Tank) text += EnemyHeroComparison.Format(heroRole, iterations, tankFights, fights);
        string folder = Path.Combine(accuracyFolder, dungeon);
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, heroRole == Role.Tank ? $"{label}.txt" : $"{label}.{heroRole.ToString().ToLowerInvariant()}.txt");
        File.WriteAllText(file, text);
        return file;
    }

    /// <summary>
    /// The log's side and the sim's side of one whole-fight file. An <see cref="ArgumentException"/> for a fight with no tank,
    /// a tank whose hero the engine has no class or default action list of, or a fight <see cref="DungeonReader.FromFight"/>
    /// refuses.
    /// </summary>
    public static EnemyAccuracyFight Fight(string name, byte[] raw, int iterations, int threads) => Fight(name, raw, iterations, threads, Role.Tank);

    /// <summary>
    /// <see cref="Fight(string, byte[], int, int)"/> with the fight's first member of <paramref name="heroRole"/> as the hero.
    /// The fight needs a tank either way: its hero names the difficulty terms.
    /// </summary>
    public static EnemyAccuracyFight Fight(string name, byte[] raw, int iterations, int threads, Role heroRole)
    {
        var log = EnemyLog.Read(raw);
        var tank = log.Members.FirstOrDefault(m => m.Role == Role.Tank);
        if (tank.Hero == null) throw new ArgumentException("the fight has no tank");
        var player = log.Members.FirstOrDefault(m => m.Role == heroRole);
        string roleName = heroRole.ToString().ToLowerInvariant();
        if (player.Hero == null) throw new ArgumentException($"the fight has no {roleName}");
        if (!Catalog.HasHero(player.Hero) || DefaultActionLists.Read(player.Hero, DefaultActionLists.DefaultName) is not { } actions)
        {
            throw new ArgumentException($"the {roleName}'s hero {player.Hero} has no class or default action list in the engine");
        }
        var build = CharacterReader.FromCombatantInfo(CombatantInfo(raw, player.ActorId), player.Name, player.Hero);
        var settings = new SimSettings(iterations, 0, DegreeOfParallelism: threads, IncomingDamage: true, Deaths: false);
        var profile = SimProfile.FromFight(new SimcProfile(build, actions), settings, raw, player.ActorId);
        var dungeon = profile.Settings.Dungeon!;
        var recorder = new EnemySimRecorder();
        var simulator = new MonteCarloSimulator(() => recorder.Attach(HeroImporter.Import(build)), AplParser.ParseScript(actions));
        var result = simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations, 1, 1, threads,
            fight: profile.Settings.FightFor(profile.Profile));
        var sim = recorder.Finish();
        sim.Seconds = result.DurationSeconds * result.Iterations;
        foreach (var ability in sim.Creatures.Values.SelectMany(c => c.Abilities.Values)) ability.Thin(iterations / SampleFights);
        var creatures = dungeon.Pulls.SelectMany(p => p.Groups).Select(g => g.CreatureId).OfType<int>().ToHashSet();
        return new EnemyAccuracyFight(name, log.Level, tank.Hero, log, sim, creatures);
    }

    /// <summary>The <c>combatantinfo</c> event of the player with actor ID <paramref name="actorId"/>.</summary>
    private static JsonObject CombatantInfo(byte[] raw, int actorId)
    {
        JsonObject? info = null;
        var head = RawFightHead.Read(raw);
        RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
        {
            if (info != null || e.Type != RawEventType.CombatantInfo || e.SourceId != actorId) return;
            info = JsonNode.Parse(raw.AsSpan(e.Start, e.Length))!.AsObject();
        });
        return info ?? throw new ArgumentException($"the tank (actor {actorId}) has no combatantinfo");
    }

    /// <summary>The <c>dungeonstart</c> event's <c>name</c> and <c>level</c>; false for a file with none.</summary>
    public static bool DungeonStart(ReadOnlySpan<byte> raw, out string name, out int level)
    {
        (name, level) = ("", 0);
        int at = raw.IndexOf("\"type\":\"dungeonstart\""u8);
        if (at < 0) return false;
        int start = raw[..at].LastIndexOf((byte)'{');
        int end = raw[at..].IndexOf((byte)'}');
        if (start < 0 || end < 0) return false;
        using var document = JsonDocument.Parse(raw[start..(at + end + 1)].ToArray());
        var root = document.RootElement;
        name = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "";
        level = root.TryGetProperty("level", out var l) && l.TryGetInt32(out int v) ? v : 0;
        return true;
    }
}
