using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Logs;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Services;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Pages;

/// <summary>The Sim page's tabs. Import is a dialog the Hero tab opens.</summary>
public enum SimTab { Hero, Modes, Advanced }

/// <summary>The fights a sim runs: a dungeon's pulls, or training dummies for the whole fight.</summary>
public enum SimMode { Dungeon, TrainingDummies }

/// <summary>What a sim runs besides its fight: the build alone, a list of builds and action lists, or a finder's variations.</summary>
public enum SimExtra { None, Compare, Finder }

/// <summary>
/// One run of a compare: a saved build (<see cref="Saved"/>), or the editor's build when null, with the action list
/// <see cref="ListValue"/> (as the picker keeps it; empty for the hero's default list).
/// </summary>
public sealed class CompareRow
{
    public ProfileEntry? Saved { get; set; }

    public string ListValue { get; set; } = "";
}

/// <summary>The Sim page's build, fight settings and messages, kept for the circuit or window while another page shows.</summary>
public sealed class SimPageState
{
    /// <summary>How far each fight's length varies at first: ±20%.</summary>
    public const double DefaultLengthVariancePercent = 20;

    public SimTab Tab { get; set; } = SimTab.Hero;

    /// <summary>
    /// The build being edited. A build of another hero puts in that hero's action list: the one last picked for them,
    /// else their default list.
    /// </summary>
    public BuildEditor Editor
    {
        get => _editor;
        set
        {
            _editor = value;
            BuildPlaced = true;
            if (!value.Build.Hero.Equals(_actionListHero, StringComparison.OrdinalIgnoreCase)) SwapActionList(value.Build.Hero);
        }
    }

    private BuildEditor _editor = new(BuildEditor.NewBuild("Rime"));

    /// <summary>
    /// True once a build replaced the first new build: a load, an import, a share link or a sim's run. The page opens the
    /// last build open only while this is false.
    /// </summary>
    public bool BuildPlaced { get; private set; }

    public CharacterBuild Build => Editor.Build;

    /// <summary>The saved build the editor shows, by name; empty for a build not saved yet.</summary>
    public string SavedName { get; set; } = "";

    public MessageState BuildStatus { get; set; } = MessageState.None;

    // The build's profile when it was last loaded, saved or started anew.
    private string _cleanProfile;

    public SimPageState() => _cleanProfile = new SimcProfile(Build, "").Format();

    /// <summary>True when the build has changed since it was last loaded, saved or started anew.</summary>
    public bool HasBuildEdits => new SimcProfile(Build, "").Format() != _cleanProfile;

    /// <summary>Marks the build as loaded, saved or started anew.</summary>
    public void MarkBuildClean() => _cleanProfile = new SimcProfile(Build, "").Format();

    /// <summary>Puts back the build as it was last loaded, saved or started anew.</summary>
    public void DiscardBuildEdits() => Editor = new BuildEditor(SimcProfile.Parse(_cleanProfile).Build);

    /// <summary>
    /// Edits <paramref name="build"/> from now on, without what the engine does not have, and shows the Hero tab. A
    /// warning names what the engine does not have.
    /// </summary>
    public void UseBuild(CharacterBuild build)
    {
        var removed = BuildEditor.RemoveUnknown(build);
        Editor = new BuildEditor(build);
        SavedName = "";
        MarkBuildClean();
        BuildStatus = removed.Count > 0
            ? new MessageState($"Left out (not in the engine): {string.Join(", ", removed)}.", MessageKind.Warning)
            : MessageState.None;
        Tab = SimTab.Hero;
    }

    /// <summary>
    /// True after the Import dialog put in a build, until the Hero tab's editor saves it: under its own name when that is
    /// free, else under the name the save dialog asks for.
    /// </summary>
    public bool ImportedBuildToSave { get; set; }

    /// <summary>A .simc profile or a build's share link pasted in Import.</summary>
    public string ProfileText { get; set; } = "";

    /// <summary>True while the Import dialog shows.</summary>
    public bool ImportOpen { get; set; }

    /// <summary>The Hero tab's cards folded to their title line, by title; every card is open at first.</summary>
    public HashSet<string> CollapsedCards { get; } = [];

    public MessageState ImportStatus { get; set; } = MessageState.None;

    /// <summary>
    /// Edits the build of <see cref="ProfileText"/> from now on, with the profile's action list when it has one, and shows
    /// the Hero tab. Each sim setting the profile has replaces the page's. <see cref="ImportStatus"/> has the error of a
    /// profile that does not parse.
    /// </summary>
    public void ImportProfile()
    {
        try
        {
            if (BuildShareLink.TryRead(ProfileText) is { } shared)
            {
                UseBuild(shared);
                ImportStatus = MessageState.None;
                return;
            }
            var sim = SimProfile.Parse(ProfileText);
            // The build first: a build of another hero puts in that hero's list, and the profile's own list replaces it.
            UseBuild(sim.Profile.Build);
            if (sim.Profile.ActionList.Trim().Length > 0)
            {
                ActionListText = sim.Profile.ActionList;
                ActionListName = "Profile's list";
                ActionListValue = "";
            }
            UseSettings(sim);
            ImportStatus = MessageState.None;
        }
        catch (FormatException e)
        {
            ImportStatus = MessageState.Error(e.Message);
        }
    }

    /// <summary>
    /// Puts <paramref name="profile"/>, a sim's profile, in the page: its build, action list and settings, on the Hero tab.
    /// Run sim then runs the profile alone: no compare or finder. False, with the reason in <see cref="ImportStatus"/>, when
    /// the profile does not parse.
    /// </summary>
    public bool LoadSim(string profile)
    {
        ProfileText = profile;
        ImportProfile();
        bool loaded = ImportStatus.Kind != MessageKind.Error;
        if (loaded) Extra = SimExtra.None;
        NotifyChanged();
        return loaded;
    }

    // Each setting of the profile's text in the page. A switched-off variance or starting Spirit keeps the page's amount.
    private void UseSettings(SimProfile sim)
    {
        var keys = sim.SettingKeys;
        var settings = sim.Settings;
        if (keys.Contains(SimProfile.Iterations)) Iterations = settings.Iterations;
        // A profile's iterations with no target error are a sim of every iteration: the profile has no target_error line at 0.
        if (keys.Contains(SimProfile.TargetError) || keys.Contains(SimProfile.Iterations)) TargetError = settings.TargetError;
        if (keys.Contains(SimProfile.Threads))
        {
            Threads = Math.Clamp(settings.DegreeOfParallelism!.Value, 1, SimThreads.Available);
            // The browser's stored choice no longer replaces the profile's.
            ThreadsRestored = true;
        }
        if (keys.Contains(SimProfile.Seed)) FirstSeed = settings.FirstSeed;
        if (keys.Contains(SimProfile.Dungeon))
        {
            var dungeon = settings.Dungeon!;
            string text = dungeon.Format();
            if (text != Dungeon.Format())
            {
                string? builtIn = DefaultDungeons.Names.FirstOrDefault(n => DungeonProfile.Parse(DefaultDungeons.Read(n)!).Format() == text);
                Dungeon = dungeon;
                DungeonEditor.CloseAll();
                DungeonValue = builtIn != null ? $"builtin/{builtIn}" : "";
                if (builtIn != null) MarkDungeonClean();
            }
            Mode = SimMode.Dungeon;
        }
        else if (keys.Contains(SimProfile.Duration) || keys.Contains(SimProfile.Targets))
        {
            Mode = SimMode.TrainingDummies;
        }
        if (keys.Contains(SimProfile.Duration)) DurationSeconds = settings.DurationSeconds;
        if (keys.Contains(SimProfile.Targets)) TrainingDummies = settings.TargetCount;
        if (keys.Contains(SimProfile.LengthVariance))
        {
            VaryLength = settings.LengthVariance > 0;
            if (VaryLength) LengthVariancePercent = settings.LengthVariance * 100;
        }
        if (keys.Contains(SimProfile.HealthFollowsTime)) HealthFollowsTime = settings.HealthFollowsTime;
        if (keys.Contains(SimProfile.Boss)) Boss = settings.Boss;
        if (keys.Contains(SimProfile.StartingSpirit))
        {
            StartWithSpirit = settings.StartingSpirit > 0;
            if (StartWithSpirit) StartingSpirit = settings.StartingSpirit;
        }
        if (keys.Contains(SimProfile.ReactionDelays)) ReactionDelays = settings.ReactionDelays;
        if (keys.Contains(SimProfile.ProcReaction)) ProcReactionMilliseconds = settings.ProcReactionSeconds * 1000;
        UseIncomingDamageSettings(sim);
    }

    // The settings a sim's profile writes only off their default. A profile with an iterations line is a sim's whole
    // profile, so its missing lines are the defaults; any other text replaces the page's value of the lines it has.
    private void UseIncomingDamageSettings(SimProfile sim)
    {
        var keys = sim.SettingKeys;
        var settings = sim.Settings;
        bool whole = keys.Contains(SimProfile.Iterations);
        if (whole || keys.Contains(SimProfile.IncomingDamage)) IncomingDamage = settings.IncomingDamage;
        if (whole || keys.Contains(SimProfile.Deaths)) Deaths = settings.Deaths;
        if (whole || keys.Contains(SimProfile.Party)) Party = settings.Party;
        if (whole || keys.Contains(SimProfile.EnemyDifficulty)) EnemyDifficulty = settings.EnemyDifficulty;
        if (whole || keys.Contains(SimProfile.ExternalHealingInterval)) ExternalHealingInterval = settings.ExternalHealingInterval;
        var pattern = settings.Pattern ?? DamagePattern.Default;
        if (whole)
        {
            Pattern = pattern;
            return;
        }
        if (keys.Contains(SimProfile.IncomingHit)) Pattern = Pattern with { Hits = pattern.Hits };
        if (keys.Contains(SimProfile.DamageSpread)) Pattern = Pattern with { Spread = pattern.Spread };
        if (keys.Contains(SimProfile.DamageIntervalSpread)) Pattern = Pattern with { IntervalSpread = pattern.IntervalSpread };
        if (keys.Contains(SimProfile.DamageScale)) Pattern = Pattern with { Scale = pattern.Scale };
    }

    /// <summary>
    /// The <c>.simc</c> profile a sim of the page runs: <paramref name="build"/> with the action list
    /// <paramref name="actionList"/>, and the page's settings. A sim's job is given this text alone.
    /// </summary>
    public string SimProfileText(CharacterBuild build, string actionList) =>
        new SimProfile(new SimcProfile(build, actionList), FightSettings(Iterations, Math.Clamp(Threads, 1, SimThreads.Available), FirstSeed, RoleOf(build.Hero))).Format();

    /// <summary>The role of the hero record named <paramref name="hero"/>: <see cref="Role.Dps"/> for a hero with none.</summary>
    public static Role RoleOf(string hero) => GameHeroData.ByName(hero)?.Role ?? Role.Dps;

    /// <summary>The role of the page's hero.</summary>
    public Role HeroRole => RoleOf(Build.Hero);

    /// <summary>True for a hero with role <see cref="Role.Tank"/> or <see cref="Role.Healer"/>: the page has the incoming damage fields.</summary>
    public bool HasIncomingDamageFields => HeroRole != Role.Dps;

    /// <summary>
    /// True when the switch of <see cref="IncomingDamage"/> is on for the page's hero. A DPS hero has no incoming damage, so the
    /// switch is off for it whatever <see cref="IncomingDamage"/> holds.
    /// </summary>
    public bool IncomingDamageOn => IncomingDamage && HasIncomingDamageFields;

    /// <summary>The setting <c>incoming_damage</c>. The page keeps it while a DPS hero shows, and writes it only for a tank or healer.</summary>
    public bool IncomingDamage { get; set; }

    /// <summary>False writes <c>deaths=false</c>.</summary>
    public bool Deaths { get; set; } = true;

    /// <summary>
    /// The <c>party_member</c> lines; null with none, which is the <see cref="StandardParty"/> of the hero's role when
    /// <see cref="IncomingDamage"/> is on.
    /// </summary>
    public IReadOnlyList<PartyMemberLine>? Party { get; set; }

    /// <summary>The members the sim has besides the hero: <see cref="Party"/>, else the standard party of the page's hero.</summary>
    public IReadOnlyList<PartyMemberLine> PartyMembers => Party ?? StandardParty.For(HeroRole, Build.Hero);

    /// <summary>The hero of <paramref name="member"/>: its line's, else the default of its role.</summary>
    public static string MemberHero(PartyMemberLine member) => member.Hero ?? StandardParty.HeroOf(member.Role ?? Role.Dps);

    /// <summary>The role of <paramref name="member"/>: its line's, else its hero's.</summary>
    public static Role MemberRole(PartyMemberLine member) => member.Role ?? RoleOf(MemberHero(member));

    /// <summary>
    /// The shares a tank <paramref name="member"/> takes: its line's, else its hero's <see cref="TankMemberShares"/>; null for a member
    /// whose hero has none, which takes each hit through the damage-taken formula.
    /// </summary>
    public static DamageTakenShares? MemberShares(PartyMemberLine member) => member.DamageTaken ?? TankMemberShares.For(MemberHero(member));

    /// <summary>Puts <paramref name="member"/> in place of member <paramref name="index"/>; the shares of a member that is no tank go.</summary>
    public void SetMember(int index, PartyMemberLine member)
    {
        var members = PartyMembers.ToList();
        members[index] = MemberRole(member) == Role.Tank ? member : member with { DamageTaken = null };
        Party = members;
    }

    /// <summary>Adds a DPS member, up to <see cref="PartyMemberLine.MaxMembers"/>.</summary>
    public void AddMember()
    {
        var members = PartyMembers.ToList();
        if (members.Count >= PartyMemberLine.MaxMembers) return;
        int number = members.Count + 1;
        while (members.Any(m => m.Name == $"Member {number}")) number++;
        members.Add(new PartyMemberLine($"Member {number}", Role.Dps, StandardParty.HeroOf(Role.Dps)));
        Party = members;
    }

    /// <summary>Removes member <paramref name="index"/>; no member left is the party of the hero alone.</summary>
    public void RemoveMember(int index)
    {
        var members = PartyMembers.ToList();
        members.RemoveAt(index);
        Party = members;
    }

    /// <summary>Sets the party to the <see cref="StandardParty"/> of the page's hero, as <c>party_member</c> lines.</summary>
    public void UseStandardParty() => Party = StandardParty.For(HeroRole, Build.Hero);

    /// <summary>The setting <c>enemy_difficulty</c>: the game's difficulty number of a training fight's damage pattern.</summary>
    public int EnemyDifficulty { get; set; } = FightOptions.DefaultEnemyDifficulty;

    /// <summary>The setting <c>external_healing_interval</c>, in seconds.</summary>
    public double ExternalHealingInterval { get; set; } = ExternalHealing.DefaultInterval;

    /// <summary>The damage pattern: its <c>incoming_hit</c> lines and settings. The page keeps it, and writes it for a tank or a healer.</summary>
    public DamagePattern Pattern { get; set; } = DamagePattern.Default;

    /// <summary>
    /// The list of <see cref="Pattern"/>: the built-in default list (no <c>incoming_hit</c> line), the profile's own lines, or
    /// none (<c>incoming_hit=none</c>).
    /// </summary>
    public PatternList PatternList => Pattern.Hits switch
    {
        null => PatternList.Default,
        [] => PatternList.None,
        _ => PatternList.Custom,
    };

    /// <summary>
    /// Sets <see cref="PatternList"/>. A custom list starts as a copy of the default list's lines, unless the pattern has
    /// lines of its own.
    /// </summary>
    public void SetPatternList(PatternList list) => Pattern = Pattern with
    {
        Hits = list switch
        {
            PatternList.Default => null,
            PatternList.None => [],
            _ => Pattern.Hits is { Count: > 0 } own ? own : [.. DamagePattern.DefaultHits],
        },
    };

    /// <summary>Puts <paramref name="kind"/> in place of line <paramref name="index"/> of the custom list.</summary>
    public void SetHit(int index, IncomingHitKind kind) => ChangeHits(hits => hits[index] = kind);

    /// <summary>
    /// Adds a line of target <paramref name="target"/>: the default list's first line of that target, else its first line
    /// of another role than the tank with the target <paramref name="target"/> (the default list has no <c>random</c> line).
    /// </summary>
    public void AddHit(IncomingHitTarget target) => ChangeHits(hits => hits.Add(NewHit(target)));

    /// <summary>The line <see cref="AddHit"/> adds for <paramref name="target"/>.</summary>
    public static IncomingHitKind NewHit(IncomingHitTarget target) =>
        DamagePattern.DefaultHits.FirstOrDefault(k => k.Target == target)
        ?? DamagePattern.DefaultHits.First(k => k.Target == IncomingHitTarget.NotTank) with { Target = target, Count = 1 };

    /// <summary>Removes line <paramref name="index"/>; no line left is a pattern of no hit (<c>incoming_hit=none</c>).</summary>
    public void RemoveHit(int index) => ChangeHits(hits => hits.RemoveAt(index));

    /// <summary>Moves line <paramref name="from"/> to place <paramref name="to"/>.</summary>
    public void MoveHit(int from, int to) => ChangeHits(hits =>
    {
        var kind = hits[from];
        hits.RemoveAt(from);
        hits.Insert(to, kind);
    });

    private void ChangeHits(Action<List<IncomingHitKind>> change)
    {
        var hits = Pattern.Kinds.ToList();
        change(hits);
        Pattern = Pattern with { Hits = hits };
    }

    /// <summary>
    /// The problem of the line <paramref name="kind"/> writes (<see cref="IncomingHitLine.Format"/>) when read back
    /// (<see cref="IncomingHitLine.Parse"/>); null for a line with none. A line that reads back as another kind has the problem
    /// of its name, which splits the line.
    /// </summary>
    public static string? HitProblem(IncomingHitKind kind)
    {
        string line = IncomingHitLine.Format(kind);
        string value = line[(SimProfile.IncomingHit.Length + 1)..];
        try
        {
            return IncomingHitLine.Parse(value) == kind ? null : $"'{kind.Name}' is no name: a name has no ',' or '='";
        }
        catch (FormatException e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Puts the settings of <paramref name="text"/>, a fight's profile from <see cref="ISimEngine.ImportFightAsync"/>, in the
    /// page: its dungeon fight, party and damage pattern, and every other setting the text has. The build, its saved name,
    /// the action list and the tab stay, since the import's text has the page's own build. The dungeon's name is a file name.
    /// </summary>
    public void LoadImportedFight(string text)
    {
        UseSettings(SimProfile.Parse(text));
        Dungeon = Dungeon with { Name = ActionListStore.ValidName(Dungeon.Name, "Imported dungeon") };
        NotifyChanged();
    }

    /// <summary>
    /// Puts <paramref name="imported"/>'s text in the page (<see cref="LoadImportedFight"/>). The message is its problem, with
    /// the page unchanged; a warning for a fight of an earlier patch than <see cref="GamePatch.Current"/>; else none.
    /// </summary>
    public MessageState UseImportedFight(ImportedProfile imported)
    {
        if (imported.Text is not { } text) return MessageState.Error(imported.Problem ?? "The fight gave no profile.");
        LoadImportedFight(text);
        return imported.CurrentPatch == false
            ? new MessageState($"This log is from before patch {GamePatch.Current.Name}: its enemies, party and hits may have changed.", MessageKind.Warning)
            : MessageState.None;
    }

    // The pattern a sim of a hero of the role writes: a DPS hero's has no incoming_hit line, and the default pattern is null.
    private DamagePattern? PatternFor(Role role)
    {
        var pattern = role == Role.Dps ? Pattern with { Hits = null } : Pattern;
        return pattern == DamagePattern.Default ? null : pattern;
    }

    public SimMode Mode { get; set; } = SimMode.TrainingDummies;

    public int Iterations { get; set; } = SimProfile.DefaultIterations;

    /// <summary>
    /// The margin of error of the mean DPS at 95% confidence, in percent of the mean, at which a sim ends; 0 for a sim of
    /// every iteration. With a target error, <see cref="Iterations"/> is the most fights.
    /// </summary>
    public double TargetError { get; set; }

    /// <summary>
    /// Sets <see cref="TargetError"/> from the page. A sim at the default iterations that gains a target error has
    /// <see cref="SimProfile.DefaultTargetErrorIterations"/> most fights, as SimulationCraft's, and one that loses it has
    /// the default iterations again.
    /// </summary>
    public void SetTargetError(double targetError)
    {
        if (TargetError <= 0 && targetError > 0 && Iterations == SimProfile.DefaultIterations)
            Iterations = SimProfile.DefaultTargetErrorIterations;
        else if (TargetError > 0 && targetError <= 0 && Iterations == SimProfile.DefaultTargetErrorIterations)
            Iterations = SimProfile.DefaultIterations;
        TargetError = targetError;
    }

    /// <summary>The seed of a sim's first fight; fight i has this seed + i.</summary>
    public int FirstSeed { get; set; } = 1;

    /// <summary>True when the targets lose their health over each fight.</summary>
    public bool HealthFollowsTime { get; set; } = true;

    public double DurationSeconds { get; set; } = SimProfile.DefaultDurationSeconds;

    /// <summary>The training dummies of a training dummy fight.</summary>
    public int TrainingDummies { get; set; } = 1;

    /// <summary>The enemies of a training dummy fight; a dungeon's pulls set their own.</summary>
    public int Targets => Mode == SimMode.TrainingDummies ? TrainingDummies : 1;

    /// <summary>The dungeon of a dungeon fight.</summary>
    public DungeonProfile Dungeon { get; set; } = DefaultDungeons.Default;

    /// <summary>The pull builder's open pulls and the pull being dragged.</summary>
    public DungeonEditor DungeonEditor { get; } = new();

    /// <summary>The dungeon picked, as kept/name ("builtin/Default", "own/Quick"); empty for one not saved yet.</summary>
    public string DungeonValue { get; set; } = $"builtin/{DefaultDungeons.DefaultName}";

    // The dungeon's text when it was last loaded or saved.
    private string _cleanDungeon = DefaultDungeons.Default.Format();

    /// <summary>True when the dungeon has changed since it was last loaded or saved.</summary>
    public bool HasDungeonEdits => Dungeon.Format() != _cleanDungeon;

    /// <summary>Marks the dungeon as loaded or saved.</summary>
    public void MarkDungeonClean() => _cleanDungeon = Dungeon.Format();

    /// <summary>A fight's length before variance: the dungeon's time limit, or <see cref="DurationSeconds"/> for training dummies.</summary>
    public double FightSeconds => Mode == SimMode.Dungeon ? Dungeon.TimeLimitSeconds : DurationSeconds;

    /// <summary>True when each fight's length varies by <see cref="LengthVariancePercent"/>.</summary>
    public bool VaryLength { get; set; } = true;

    public double LengthVariancePercent { get; set; } = DefaultLengthVariancePercent;

    /// <summary>True when the training dummies are bosses: Ruby's Blessing of the Conqueror counts only then.</summary>
    public bool Boss { get; set; } = true;

    /// <summary>True when the hero starts each fight with <see cref="StartingSpirit"/> Spirit Points.</summary>
    public bool StartWithSpirit { get; set; }

    public double StartingSpirit { get; set; } = 100;

    /// <summary>True when the hero takes a player's time to cast once the global cooldown, a cast or a channel lets them.</summary>
    public bool ReactionDelays { get; set; } = true;

    /// <summary>Milliseconds a proc's gain takes to reach the action lists; 0 for at once.</summary>
    public double ProcReactionMilliseconds { get; set; } = SimSettings.DefaultProcReactionSeconds * 1000;

    /// <summary>
    /// The settings of <paramref name="iterations"/> fights of this fight on <paramref name="threads"/> threads, the first
    /// with seed <paramref name="firstSeed"/>.
    /// </summary>
    public SimSettings FightSettings(int iterations, int threads, int firstSeed = 1, Role? role = null) => new(iterations, FightSeconds, Targets, firstSeed,
        DegreeOfParallelism: threads,
        LengthVariance: VaryLength ? LengthVariancePercent / 100 : 0,
        HealthFollowsTime: HealthFollowsTime,
        StartingSpirit: StartWithSpirit ? StartingSpirit : 0,
        Boss: Boss,
        Dungeon: Mode == SimMode.Dungeon ? Dungeon : null,
        ReactionDelays: ReactionDelays,
        ProcReactionSeconds: ProcReactionMilliseconds / 1000,
        TargetError: TargetError,
        Deaths: Deaths,
        Party: Party,
        IncomingDamage: IncomingDamage && (role ?? HeroRole) != Role.Dps,
        EnemyDifficulty: EnemyDifficulty,
        ExternalHealingInterval: ExternalHealingInterval,
        Pattern: PatternFor(role ?? HeroRole));

    public SimExtra Extra { get; set; } = SimExtra.None;

    public List<CompareRow> CompareRows { get; } = [];

    public FinderKind Finder { get; set; } = FinderKind.Aspects;

    public FinderRanks FinderRanks { get; set; } = FinderRanks.NextRank;

    /// <summary>Threads a sim runs on: at first <see cref="SimThreads.Default"/>, until the browser's stored choice is read.</summary>
    public int Threads { get; set; } = SimThreads.Default;

    /// <summary>The browser's stored choice of <see cref="Threads"/> has been read (once for the circuit or window).</summary>
    public bool ThreadsRestored { get; set; }

    /// <summary>The action list picked, as kept/hero/name; empty for one that came with an imported profile.</summary>
    public string ActionListValue { get; set; } = $"builtin/Rime/{Core.APL.DefaultActionLists.DefaultName}";

    public string ActionListName { get; set; } = Core.APL.DefaultActionLists.DefaultName;

    /// <summary>The text of the action list picked; null for the hero's built-in default list.</summary>
    public string? ActionListText { get; set; }

    // The hero whose action list is picked, and the list last picked for each other hero.
    private string _actionListHero = "Rime";
    private readonly Dictionary<string, (string Value, string Name, string? Text)> _heroActionLists = new(StringComparer.OrdinalIgnoreCase);

    private void SwapActionList(string hero)
    {
        _heroActionLists[_actionListHero] = (ActionListValue, ActionListName, ActionListText);
        (ActionListValue, ActionListName, ActionListText) = _heroActionLists.TryGetValue(hero, out var last)
            ? last
            : ($"builtin/{hero}/{Core.APL.DefaultActionLists.DefaultName}", Core.APL.DefaultActionLists.DefaultName, null);
        _actionListHero = hero;
    }

    public MessageState Status { get; set; } = MessageState.None;

    // Each hero's action-list editor on the Modes tab, kept while another hero's build shows.
    private readonly Dictionary<string, Apl.ActionListsState> _actionListEditors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The Modes tab's action-list editor of <paramref name="hero"/>, its own for each hero.</summary>
    public Apl.ActionListsState ActionListEditor(string hero, ISimEngine engine)
    {
        if (!_actionListEditors.TryGetValue(hero, out var editor)) _actionListEditors[hero] = editor = new Apl.ActionListsState(engine);
        return editor;
    }

    /// <summary>True when the Modes tab shows the action list's editor under its picker.</summary>
    public bool ActionListEditorOpen { get; set; }

    /// <summary>Raised when something outside the Sim page changes its build (a sim's run loaded), so the page shows it.</summary>
    public event Action? Changed;

    /// <summary>Tells the Sim page its build or tab changed.</summary>
    public void NotifyChanged() => Changed?.Invoke();
}
