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

public enum SimTab { Hero, Modes, Advanced }

public enum SimMode { Dungeon, TrainingDummies }

public enum SimExtra { None, Compare, Finder }

public sealed class CompareRow
{
    public ProfileEntry? Saved { get; set; }

    public string ListValue { get; set; } = "";
}

public sealed class SimPageState
{
    public const double DefaultLengthVariancePercent = 20;
    public const double DefaultStartingSpirit = 100;

    public SimTab Tab { get; set; } = SimTab.Hero;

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

    public bool BuildPlaced { get; private set; }

    public CharacterBuild Build => Editor.Build;

    public string SavedName { get; set; } = "";

    public MessageState BuildStatus { get; set; } = MessageState.None;

    private string _cleanProfile;

    public SimPageState() => _cleanProfile = new SimcProfile(Build, "").Format();

    public bool HasBuildEdits => new SimcProfile(Build, "").Format() != _cleanProfile;

    public void MarkBuildClean() => _cleanProfile = new SimcProfile(Build, "").Format();

    public void DiscardBuildEdits() => Editor = new BuildEditor(SimcProfile.Parse(_cleanProfile).Build);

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

    public bool ImportedBuildToSave { get; set; }

    public string ProfileText { get; set; } = "";

    public bool ImportOpen { get; set; }

    public HashSet<string> CollapsedCards { get; } = [];

    public MessageState ImportStatus { get; set; } = MessageState.None;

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
        catch (FormatException exception)
        {
            ImportStatus = MessageState.Error(exception.Message);
        }
    }

    public bool LoadSim(string profile)
    {
        ProfileText = profile;
        ImportProfile();
        var loaded = ImportStatus.Kind != MessageKind.Error;
        if (loaded) Extra = SimExtra.None;
        NotifyChanged();
        return loaded;
    }

    private void UseSettings(SimProfile sim)
    {
        var keys = sim.SettingKeys;
        var settings = sim.Settings;
        if (keys.Contains(SimProfile.Iterations)) Iterations = settings.Iterations;
        if (keys.Contains(SimProfile.TargetError) || keys.Contains(SimProfile.Iterations)) TargetError = settings.TargetError;
        if (keys.Contains(SimProfile.Threads))
        {
            Threads = Math.Clamp(settings.DegreeOfParallelism!.Value, 1, SimThreads.Available);
            ThreadsRestored = true;
        }
        if (keys.Contains(SimProfile.Seed)) FirstSeed = settings.FirstSeed;
        if (keys.Contains(SimProfile.Dungeon))
        {
            var dungeon = settings.Dungeon!;
            var text = dungeon.Format();
            if (text != Dungeon.Format())
            {
                var builtIn = DefaultDungeons.Names.FirstOrDefault(n => DungeonProfile.Parse(DefaultDungeons.Read(n)!).Format() == text);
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
            if (VaryLength) LengthVariancePercent = settings.LengthVariance * Core.Domain.Percentage.PerFraction;
        }
        if (keys.Contains(SimProfile.HealthFollowsTime)) HealthFollowsTime = settings.HealthFollowsTime;
        if (keys.Contains(SimProfile.Boss)) Boss = settings.Boss;
        if (keys.Contains(SimProfile.StartingSpirit))
        {
            StartWithSpirit = settings.StartingSpirit > 0;
            if (StartWithSpirit) StartingSpirit = settings.StartingSpirit;
        }
        if (keys.Contains(SimProfile.ReactionDelays)) ReactionDelays = settings.ReactionDelays;
        if (keys.Contains(SimProfile.ProcReaction)) ProcReactionMilliseconds = settings.ProcReactionSeconds * Core.Engine.SimTime.MillisecondsPerSecond;
        UseIncomingDamageSettings(sim);
    }

    private void UseIncomingDamageSettings(SimProfile sim)
    {
        var keys = sim.SettingKeys;
        var settings = sim.Settings;
        var whole = keys.Contains(SimProfile.Iterations);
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

    public string SimProfileText(CharacterBuild build, string actionList) =>
        new SimProfile(new SimcProfile(build, actionList), FightSettings(Iterations, Math.Clamp(Threads, 1, SimThreads.Available), FirstSeed, RoleOf(build.Hero))).Format();

    public static Role RoleOf(string hero) => GameHeroData.ByName(hero)?.Role ?? Role.Dps;

    public Role HeroRole => RoleOf(Build.Hero);

    public bool HasIncomingDamageFields => HeroRole != Role.Dps;

    public bool IncomingDamageOn => IncomingDamage && HasIncomingDamageFields;

    public bool IncomingDamage { get; set; } = true;

    public bool Deaths { get; set; } = true;

    public IReadOnlyList<PartyMemberLine>? Party { get; set; }

    public IReadOnlyList<PartyMemberLine> PartyMembers => Party ?? StandardParty.For(HeroRole, Build.Hero);

    public static string MemberHero(PartyMemberLine member) => member.Hero ?? StandardParty.HeroOf(member.Role ?? Role.Dps);

    public static Role MemberRole(PartyMemberLine member) => member.Role ?? RoleOf(MemberHero(member));

    public static DamageTakenShares? MemberShares(PartyMemberLine member) => member.DamageTaken ?? TankMemberShares.For(GameHeroData.ByName(MemberHero(member)));

    public void SetMember(int index, PartyMemberLine member)
    {
        var members = PartyMembers.ToList();
        members[index] = MemberRole(member) == Role.Tank ? member : member with { DamageTaken = null };
        Party = members;
    }

    public void AddMember()
    {
        var members = PartyMembers.ToList();
        if (members.Count >= PartyMemberLine.MaxMembers) return;
        var number = members.Count + 1;
        while (members.Any(m => m.Name == $"Member {number}")) number++;
        members.Add(new PartyMemberLine($"Member {number}", Role.Dps, StandardParty.HeroOf(Role.Dps)));
        Party = members;
    }

    public void RemoveMember(int index)
    {
        var members = PartyMembers.ToList();
        members.RemoveAt(index);
        Party = members;
    }

    public void UseStandardParty() => Party = StandardParty.For(HeroRole, Build.Hero);

    public int EnemyDifficulty { get; set; } = FightOptions.DefaultEnemyDifficulty;

    public double ExternalHealingInterval { get; set; } = ExternalHealing.DefaultInterval;

    public DamagePattern Pattern { get; set; } = DamagePattern.Default;

    public PatternList PatternList => Pattern.Hits switch
    {
        null => PatternList.Default,
        [] => PatternList.None,
        _ => PatternList.Custom,
    };

    public void SetPatternList(PatternList list) => Pattern = Pattern with
    {
        Hits = list switch
        {
            PatternList.Default => null,
            PatternList.None => [],
            _ => Pattern.Hits is { Count: > 0 } own ? own : [.. DamagePattern.DefaultHits],
        },
    };

    public void SetHit(int index, IncomingHitKind kind) => ChangeHits(hits => hits[index] = kind);

    public void AddHit(IncomingHitTarget target) => ChangeHits(hits => hits.Add(NewHit(target)));

    public static IncomingHitKind NewHit(IncomingHitTarget target) =>
        DamagePattern.DefaultHits.FirstOrDefault(k => k.Target == target)
        ?? DamagePattern.DefaultHits.First(k => k.Target == IncomingHitTarget.NotTank) with { Target = target, Count = 1 };

    public void RemoveHit(int index) => ChangeHits(hits => hits.RemoveAt(index));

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

    public static string? HitProblem(IncomingHitKind kind)
    {
        var line = IncomingHitLine.Format(kind);
        var value = line[(SimProfile.IncomingHit.Length + 1)..];
        try
        {
            return IncomingHitLine.Parse(value) == kind ? null : $"'{kind.Name}' is no name: a name has no ',' or '='";
        }
        catch (FormatException exception)
        {
            return exception.Message;
        }
    }

    public void LoadImportedFight(string text)
    {
        UseSettings(SimProfile.Parse(text));
        Dungeon = Dungeon with { Name = ActionListStore.ValidName(Dungeon.Name, "Imported dungeon") };
        NotifyChanged();
    }

    public MessageState UseImportedFight(ImportedProfile imported)
    {
        if (imported.Text is not { } text) return MessageState.Error(imported.Problem ?? "The fight gave no profile.");
        LoadImportedFight(text);
        return imported.CurrentPatch == false
            ? new MessageState($"This log is from before patch {GamePatch.Current.Name}: its enemies, party and hits may have changed.", MessageKind.Warning)
            : MessageState.None;
    }

    public MessageState UseImportedParty(ImportedProfile imported)
    {
        if (imported.Text is not { } text) return MessageState.Error(imported.Problem ?? "The fight gave no profile.");
        Party = SimProfile.Parse(text).Settings.Party ?? [];
        NotifyChanged();
        return imported.CurrentPatch == false
            ? new MessageState($"This log is from before patch {GamePatch.Current.Name}: its party may have changed.", MessageKind.Warning)
            : MessageState.None;
    }

    public static IReadOnlyList<string> IncomingKeys { get; } =
        [SimProfile.IncomingDamage, SimProfile.Deaths, SimProfile.ExternalHealingInterval, SimProfile.EnemyDifficulty];

    public static IReadOnlyList<string> PartyKeys { get; } = [SimProfile.Party, .. PartyMemberLine.Keys];

    public static IReadOnlyList<string> PatternKeys { get; } = [SimProfile.IncomingHit, .. SimProfile.PatternSettingNames];

    public string LinesOf(IReadOnlyCollection<string> keys)
    {
        if (keys.Contains(SimProfile.Party)) return SimProfile.FormatParty(PartyMembers).TrimEnd('\n');
        var settings = FightSettings(Iterations, 1, FirstSeed) with { IncomingDamage = IncomingDamage, Party = PartyMembers };
        var lines = new SimProfile(new SimcProfile(Build, ""), settings).Format().Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Where(l => keys.Contains(SimProfile.KeyOf(l.Trim())));
        return string.Join('\n', lines);
    }

    public void UseLines(string text, IReadOnlyCollection<string> keys)
    {
        var settings = SimProfile.Parse($"{new SimcProfile(Build, "").Format()}\n{text}").Settings;
        if (keys.Contains(SimProfile.IncomingDamage)) IncomingDamage = settings.IncomingDamage;
        if (keys.Contains(SimProfile.Deaths)) Deaths = settings.Deaths;
        if (keys.Contains(SimProfile.ExternalHealingInterval)) ExternalHealingInterval = settings.ExternalHealingInterval;
        if (keys.Contains(SimProfile.EnemyDifficulty)) EnemyDifficulty = settings.EnemyDifficulty;
        if (keys.Contains(SimProfile.Party)) Party = settings.Party;
        if (keys.Contains(SimProfile.IncomingHit)) Pattern = settings.Pattern ?? DamagePattern.Default;
    }

    private DamagePattern? PatternFor(Role role)
    {
        var pattern = role == Role.Dps ? Pattern with { Hits = null } : Pattern;
        return pattern == DamagePattern.Default ? null : pattern;
    }

    public SimMode Mode { get; set; } = SimMode.TrainingDummies;

    public int Iterations { get; set; } = SimProfile.DefaultIterations;

    public double TargetError { get; set; }

    public void SetTargetError(double targetError)
    {
        if (TargetError <= 0 && targetError > 0 && Iterations == SimProfile.DefaultIterations)
            Iterations = SimProfile.DefaultTargetErrorIterations;
        else if (TargetError > 0 && targetError <= 0 && Iterations == SimProfile.DefaultTargetErrorIterations)
            Iterations = SimProfile.DefaultIterations;
        TargetError = targetError;
    }

    public int FirstSeed { get; set; } = 1;

    public bool HealthFollowsTime { get; set; } = true;

    public double DurationSeconds { get; set; } = SimProfile.DefaultDurationSeconds;

    public int TrainingDummies { get; set; } = 1;

    public int Targets => Mode == SimMode.TrainingDummies ? TrainingDummies : 1;

    public DungeonProfile Dungeon { get; set; } = DefaultDungeons.Default;

    public DungeonEditor DungeonEditor { get; } = new();

    public string DungeonValue { get; set; } = $"builtin/{DefaultDungeons.DefaultName}";

    private string _cleanDungeon = DefaultDungeons.Default.Format();

    public bool HasDungeonEdits => Dungeon.Format() != _cleanDungeon;

    public void MarkDungeonClean() => _cleanDungeon = Dungeon.Format();

    public double FightSeconds => Mode == SimMode.Dungeon ? Dungeon.TimeLimitSeconds : DurationSeconds;

    public bool VaryLength { get; set; } = true;

    public double LengthVariancePercent { get; set; } = DefaultLengthVariancePercent;

    public bool Boss { get; set; } = true;

    public bool StartWithSpirit { get; set; }

    public double StartingSpirit { get; set; } = DefaultStartingSpirit;

    public bool ReactionDelays { get; set; } = true;

    public double ProcReactionMilliseconds { get; set; } = SimSettings.DefaultProcReactionSeconds * Core.Engine.SimTime.MillisecondsPerSecond;

    public SimSettings FightSettings(int iterations, int threads, int firstSeed = 1, Role? role = null) => new(iterations, FightSeconds, Targets, firstSeed,
        DegreeOfParallelism: threads,
        LengthVariance: VaryLength ? LengthVariancePercent / Core.Domain.Percentage.PerFraction : 0,
        HealthFollowsTime: HealthFollowsTime,
        StartingSpirit: StartWithSpirit ? StartingSpirit : 0,
        Boss: Boss,
        Dungeon: Mode == SimMode.Dungeon ? Dungeon : null,
        ReactionDelays: ReactionDelays,
        ProcReactionSeconds: ProcReactionMilliseconds / Core.Engine.SimTime.MillisecondsPerSecond,
        TargetError: TargetError,
        Deaths: Deaths,
        Party: Party,
        IncomingDamage: IncomingDamage,
        EnemyDifficulty: EnemyDifficulty,
        ExternalHealingInterval: ExternalHealingInterval,
        Pattern: PatternFor(role ?? HeroRole));

    public SimExtra Extra { get; set; } = SimExtra.None;

    public List<CompareRow> CompareRows { get; } = [];

    public FinderKind Finder { get; set; } = FinderKind.Aspects;

    public FinderRanks FinderRanks { get; set; } = FinderRanks.NextRank;

    public int Threads { get; set; } = SimThreads.Default;

    public bool ThreadsRestored { get; set; }

    public string ActionListValue { get; set; } = $"builtin/Rime/{Core.APL.DefaultActionLists.DefaultName}";

    public string ActionListName { get; set; } = Core.APL.DefaultActionLists.DefaultName;

    public string? ActionListText { get; set; }

    private string _actionListHero = "Rime";
    private readonly record struct HeroActionList(string Selected, string Name, string? Text);

    private readonly Dictionary<string, HeroActionList> _heroActionLists = new(StringComparer.OrdinalIgnoreCase);

    private void SwapActionList(string hero)
    {
        _heroActionLists[_actionListHero] = new HeroActionList(ActionListValue, ActionListName, ActionListText);
        (ActionListValue, ActionListName, ActionListText) = _heroActionLists.TryGetValue(hero, out var last)
            ? last
            : new HeroActionList($"builtin/{hero}/{Core.APL.DefaultActionLists.DefaultName}", Core.APL.DefaultActionLists.DefaultName, null);
        _actionListHero = hero;
    }

    public MessageState Status { get; set; } = MessageState.None;

    private readonly Dictionary<string, Apl.ActionListsState> _actionListEditors = new(StringComparer.OrdinalIgnoreCase);

    public Apl.ActionListsState ActionListEditor(string hero, ISimEngine engine)
    {
        if (!_actionListEditors.TryGetValue(hero, out var editor)) _actionListEditors[hero] = editor = new Apl.ActionListsState(engine);
        return editor;
    }

    public bool ActionListEditorOpen { get; set; }

    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();
}
