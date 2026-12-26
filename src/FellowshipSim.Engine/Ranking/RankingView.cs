using System.Globalization;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class RankingView
{
    public const string BaseLabel = "Current build";

    public const string TieText = "Tie with the best";

    public const string AssumptionsText = "Expected gain is per drop, and the chance of a gain is per run. Both assume that items of one rarity have equal weights, that rolls are independent, " +
        "that a run can drop an item again, and that a Low roll has the low item level and a High roll the high one. The game's server picks the items, so the game data does not have these rules.";

    public const string NoChangeText = "No change of the kinds checked has a gain above its margin of error.";

    public const string RandomRerollText = "Random reroll";

    public const string MinusSign = "−";

    private const double MostChanceShown = 0.999;

    public const string OrderText = "Rows that reached a later stage are first. The rows of one stage are in the order of their gain";

    public const string FewestChangesText = "Prefer the fewest changed pieces among ties";

    public const string StageTitle = "Stage";

    public const string FromBestTitle = "From best";

    public const string LossLimitTitle = "Largest loss allowed";

    private readonly CultureInfo _culture;

    private readonly bool _preferFewestChanges;

    public RankingView(SavedRanking ranking, CharacterBuild worn, CultureInfo culture, bool preferFewestChanges = true)
    {
        _preferFewestChanges = preferFewestChanges;
        Ranking = ranking;
        Worn = worn;
        _culture = culture;
        Lines = RankingGroups.Lines(ranking, worn);
        Best = Lines.FirstOrDefault() is { } first && (IsCustomizations || first.OverTheLimit == null) && (IsCustomizations || Gain(first.Result) > 0) && (!IsBag || Verdict(first.Result) > 0) ? PickOf(first) : null;
        BestBuild = Best?.Row.Change.ApplyTo(worn);
        Ties = Best != null ? Lines.Count(l => l.TiesTheBest) : IsBag ? Lines.Count(l => l.OverTheLimit == null && RankComparison.Tie(l.Result, Base)) : 0;
        Better = Lines.Count(IsBetter);
    }

    public SavedRanking Ranking { get; }

    public CharacterBuild Worn { get; }

    public IReadOnlyList<RankingLine> Lines { get; }

    public RankingLine? Best { get; }

    public CharacterBuild? BestBuild { get; }

    public int Ties { get; }

    public int Better { get; }

    public bool IsBag => Ranking.Kind == RankingKind.BestInBag;

    public bool IsCustomizations => Ranking.Customizations != null;

    public RankRow Base => Ranking.Result.Base;

    public RankFocus Focus => Ranking.Focus;

    public string Unit => Focus.Measure == RankMeasure.Balance ? Focus.Name : RankFocus.UnitOf(Focus.Measure);

    public string GainTitle => Focus.Survival == null ? "Gain" : $"{Unit} gain";

    public bool LowerIsBetter => RankFocus.LowerIsBetter(Focus.Measure);

    public string? UnitTip => Focus.Measure switch
    {
        RankMeasure.Ehrps => "External healing required a second. Lower is better.",
        RankMeasure.Hps => "The hero's healing and absorbs a second",
        RankMeasure.Balance => $"The balance score, {MeanText(FightScale.WornBalance)} for the current build. {BalanceText}",
        _ => null,
    };

    public string BalanceText => Focus.Survival == RankMeasure.Ehrps
        ? $"A gain is the mean of the DPS gain and the fall of EHRPS in percent of the {(Ranking.Result.BaseDtps is { } taken ? $"{NumberText(taken)} damage" : "damage")} taken a second."
        : "A gain is the mean of the DPS gain and the HPS gain.";

    public string? FocusText => Focus.Survival == null ? null : $"Focus: {Focus.Name}.{(Focus.Measure == RankMeasure.Balance ? $" {BalanceText}" : "")}{(LimitText is { } limit ? $" {LossLimitTitle}: {limit} of DPS or {RankFocus.UnitOf(Focus.Survival.Value)}." : "")}";

    public string? LimitText => Ranking.LossLimit is { } limit ? $"{limit.ToString("0.##", _culture)}%" : null;

    public string? EveryGainIsOverText => Better == 0 && (IsCustomizations ? Ranking.Customizations is { Steps.Count: 0, StoppedByTheLossLimit: true } : Lines.Any(l => l.OverTheLimit != null && Verdict(l.Result) > 0))
        ? $"Every gain above its margin of error is over the {LimitText} limit."
        : null;

    public string NothingChangedText => EveryGainIsOverText ?? NoChangeText;

    public string OverTheLimitTitle => RankingGroups.OverTheLimitTitle(Ranking.LossLimit ?? 0);

    public string BaseText => string.Join(", ", ValuesOf(Base).Select(v => $"{v.Mean} {v.Unit}"));

    public string BaseMarginText => string.Join(", ", ValuesOf(Base).Select(v => $"± {v.Margin}"));

    public string GainsText(IReadOnlyList<RankGain> gains) => string.Join(" · ", gains.Select(g => $"{RankFocus.UnitOf(g.Measure)} {GainText(g)} ± {MarginText(g)}"));

    public IReadOnlyList<RankValue> ValuesOf(RankRow row) => row is { Dps: { } dps, Survival: { } survival } && Focus.Survival is { } measure
        ? [ValueOf(dps, RankMeasure.Dps), ValueOf(survival, measure)]
        : [new RankValue(Unit, MeanText(row.Mean), MeanText(row.Margin))];

    public string MeanText(double mean) => mean.ToString(IsBalance ? "N2" : "N0", _culture);

    public string BestText => Best?.Row.Label ?? (IsBag ? "the gear worn" : EveryGainIsOverText != null ? $"every gain is over the {LimitText} limit" : "nothing beat the current build");

    public string TiesLabel => IsBag && Best == null ? "Ties of the gear worn" : "Ties with the best";

    public string BetterText => $"{(Ranking.LeftOutRows > 0 && Better > 0 ? "At least " : "")}{NumberText(Better)} of {NumberText(Lines.Count + Ranking.LeftOutRows)}";

    public string WornIsBestText => $"The gear worn is the best of the bag{(Lines.Any(l => l.OverTheLimit != null) ? $" within the {LimitText} limit" : "")}{(Ties > 0 ? $", with {Ties} {(Ties == 1 ? "tie" : "ties")} below" : "")}.";

    public string? PreferredText => Best is { Place: > 1 } best && Lines[0].Pieces.Count is var most
        ? $"This gear ties with row 1 and has {ChangedText(best.Pieces.Count)}. Row 1 has {ChangedText(most)}."
        : null;

    public string? LeftOutText => Ranking.LeftOutRows > 0
        ? $"The best {NumberText(Lines.Count)} rows are here. {NumberText(Ranking.LeftOutRows)} more ranked below them."
        : null;

    public IReadOnlyList<RankingGroup> Groups(RankingGrouping grouping)
    {
        if (!IsBag)
        {
            return [.. (Ranking.Kind == RankingKind.Droptimizer ? RankingGroups.By(grouping, Lines, Ranking.Drops) : [new RankingGroup(null, Lines)])
                .Select(g => g.Lines.Count == 0 ? g : g with { CurrentBuildAt = PlaceOfCurrentBuildIn(g.Lines), OverTheLimitAt = FirstOverTheLimitIn(g.Lines) })];
        }
        var groups = RankingGroups.OfBag(Ranking, Lines, _preferFewestChanges);
        if (Best == null) return groups;
        var last = groups.Count(g => g.OverTheLimitAt == null) - 1;
        return [.. groups.Select((g, i) => i == last ? g with { CurrentBuildAt = i == 0 ? g.Lines.Count : PlaceOfCurrentBuildIn(g.Lines) } : g)];
    }

    public bool IsBetter(RankingLine line) => line.OverTheLimit == null && Verdict(line.Result) > 0;

    private static int? FirstOverTheLimitIn(IReadOnlyList<RankingLine> lines) => lines.Index().Where(l => l.Item.OverTheLimit != null).Select(l => (int?)l.Index).FirstOrDefault();

    public double Gain(RankRow row) => RankComparison.Gain(Ranking.Measure, row, Base);

    public double Margin(RankRow row) => RankComparison.Margin(row, Base);

    public int Verdict(RankRow row) => RankComparison.Verdict(Ranking.Measure, row, Base);

    public double Percent(double amount) => PercentOf(amount, Base);

    public string GainText(RankRow row) => Signed(Percent(Gain(row)));

    public string MarginText(RankRow row) => Unsigned(Percent(Margin(row)));

    public string GainText(CustomizationStep step) => Signed(PercentOf(RankComparison.Gain(Ranking.Measure, step.After, step.Before), step.Before));

    public string MarginText(CustomizationStep step) => Unsigned(PercentOf(RankComparison.Margin(step.After, step.Before), step.Before));

    public RankGain? GainOf(RankRow row, RankMeasure measure) => GainOf(row, Base, measure);

    public RankGain? GainOf(CustomizationStep step, RankMeasure measure) => GainOf(step.After, step.Before, measure);

    public IReadOnlyList<RankGain> OtherGainsOf(RankRow row) => [.. Focus.OtherMeasures.Select(m => GainOf(row, m)).OfType<RankGain>()];

    public IReadOnlyList<RankGain> OtherGainsOf(CustomizationStep step) => [.. Focus.OtherMeasures.Select(m => GainOf(step, m)).OfType<RankGain>()];

    public string? LossText(RankingLine line) => line.OverTheLimit is { } over ? $"{LossOf(over)}, over the {LimitText} limit" : LossText(line.Result);

    private string? LossText(RankRow row) => Verdict(row) > 0 ? LossText(OtherGainsOf(row)) : null;

    public string? LossText(CustomizationStep step) => LossText(OtherGainsOf(step));

    public RankGain? FromBest(RankRow row)
    {
        if (Best == null || row == Lines[0].Result) return null;
        var leader = Lines[0].Result;
        var margin = row == Base ? Margin(leader) : row.BestMargin ?? Math.Sqrt(row.Margin * row.Margin + leader.Margin * leader.Margin);
        return new(Focus.Measure, Percent(Gain(row) - Gain(leader)), Percent(margin));
    }

    public RowStage? StageOf(RankRow row)
    {
        var report = Ranking.Result.Stages.ElementAtOrDefault(row.LastStage - 1);
        if (row.Precision is not { } precision) return report == null ? null : new(row.LastStage, $"{StageTitle} {row.LastStage}", StageText(report, row.LastStage));
        var percent = report?.TargetError is > 0 and var error ? error : RankPrecisions.PercentOf(Focus.PrecisionMeasure, precision);
        return new(RankPrecisions.NumberOf(precision), RankPrecisions.NameOf(precision), $"{RankPrecisions.StageTextOf(precision)}: a margin of ±{percent.ToString("0.##", _culture)}% or less");
    }

    public IReadOnlyList<RankingDetail> Details
    {
        get
        {
            var settings = Ranking.Settings;
            var details = new List<RankingDetail>();
            if (settings.Dungeon == null)
            {
                details.Add(new("Fight length", $"{settings.DurationSeconds.ToString("0.###", _culture)} s"));
                details.Add(new("Targets", SimProfileReportHead.FightOf(settings)[0]));
            }
            else
            {
                details.Add(new("Dungeon", string.Join(", ", SimProfileReportHead.FightOf(settings))));
                if (Ranking.Result.Results.FirstOrDefault(r => r.CandidateId == null) is { } full) details.Add(new("Mean length", TimeText(full.Result.DurationSeconds)));
            }
            if (Focus.Survival != null) details.Add(new("Focus", Focus.Name));
            if (LimitText is { } limit) details.Add(new(LossLimitTitle, limit));
            if (Best != null) details.Add(new("Margin of the best row", $"± {MarginText(Best.Result)}"));
            var candidates = Ranking.Customizations?.Candidates ?? Ranking.Bag?.Simmed ?? Ranking.Rows.Count + Ranking.LeftOutRows;
            if (candidates > 0) details.Add(new(IsCustomizations ? "Changes simmed" : "Candidates", NumberText(candidates)));
            var fights = Ranking.Result.Stages.Sum(s => s.Fights) + (Ranking.Customizations?.Fights ?? 0);
            if (fights > 0) details.Add(new("Fights of the stages", NumberText(fights)));
            if (Ranking.Details is { } run)
            {
                details.Add(new("Time taken", TimeText(run.Seconds)));
                details.Add(new("Engine version", run.EngineVersion));
            }
            if (settings.Seeds is { } seeds) details.Add(new("Seed", seeds.Run.ToString()));
            return details;
        }
    }

    public string GainText(RankGain gain) => Signed(gain.Percent);

    public string MarginText(RankGain gain) => Unsigned(gain.MarginPercent);

    public string ExpectedGainText(DungeonGain gain) => Signed(Percent(gain.ExpectedGain));

    public string ChanceText(DungeonGain gain) =>
        (gain.Chance is > MostChanceShown and < 1 ? "> " : "") + (gain.Chance < 1 ? Math.Min(gain.Chance, MostChanceShown) : gain.Chance).ToString("0.#%", _culture);

    public string? NotOfferedText(DungeonGain gain) => gain.Offered ? null : $"not at {Ranking.Drops!.Run.Title}";

    public static string VerdictText(int verdict) => verdict switch { > 0 => "Better", < 0 => "Worse", _ => "Too close to call" };

    public string VerdictText(RankRow row) => VerdictText(Verdict(row));

    public string VerdictTip(RankRow row) =>
        $"{MeanText(row.Mean)} {Unit} against {MeanText(Base.Mean)}. Chance alone could move the difference by up to {MeanText(Margin(row))}{(IsBalance ? "" : $" {Unit}")} over {NumberText(row.Fights)} fights.{OtherGainsText(row)}";

    public string GroupText(RankingGroup group)
    {
        if (IsBag && group.Lines.Count == 0) return "no ties";
        if (IsBag) return RankingCount.Combinations(group.Lines.Count, _culture);
        if (group.Lines.Count == 0) return "no candidate";
        var better = $"{group.Lines.Count(IsBetter)} of {group.Lines.Count} better";
        return group.Lines[0].OverTheLimit == null ? $"{GainText(group.Lines[0].Result)} best · {better}" : $"none within the {LimitText} limit · {better}";
    }

    public GearItem? ItemOf(GearPiece piece) => GearItem.Find(Worn.Hero, piece.ItemId);

    public string ReplacedText(GearPiece piece)
    {
        if (Worn.Gear.FirstOrDefault(p => p.Slot == piece.Slot) is not { } worn || ItemOf(worn) is not { } item) return "Empty slot";
        var name = item.WeaponPower is { } power ? $"{item.Name}, {power}" : item.Name;
        if (!item.IsTopDrop(worn.ItemLevel, worn.Rarity)) name = $"{name}, {worn.Rarity} {worn.ItemLevel}";
        return worn.Tempers < item.MaxTempersAt(worn.ItemLevel, worn.Rarity) ? $"{name} ({RankingCount.Tempers(worn.Tempers, _culture)})" : name;
    }

    public string PieceText(GearPiece piece) =>
        $"{GearSlots.Label(piece.Slot)}{(ItemOf(piece)?.IsTopDrop(piece.ItemLevel, piece.Rarity) == false ? $", {piece.Rarity} {piece.ItemLevel}" : "")}, for {ReplacedText(piece)}";

    public string SlotsText(RankingLine line) => string.Join(", ", line.Pieces.Select(p => GearSlots.Label(p.Slot)));

    public IReadOnlyList<string> ChangeTexts(SavedRankingRow row) =>
    [
        .. row.Removed.Count > 0 ? [$"Removes {ModifiersText(row.Removed)}"] : Array.Empty<string>(),
        .. row.Change.ProtectiveEnchantIds is { Count: 0 } ? [$"Removes the protective enchants: a necklace has them from item level {GameGearData.NecklaceTreeItemLevel}"] : Array.Empty<string>(),
        .. row.Added.Count > 0 ? [$"Adds {ModifiersText(row.Added)}"] : Array.Empty<string>(),
    ];

    public string DropsText => Ranking.Drops is { } drops
        ? $"Drops of {drops.Run.Title}{(drops.Run.RaisesTheLowestSlot ? $", {drops.Run.CasualRarity}" : "")}. {DropTempersText}"
        : DropTempersText;

    public string? BagText => Ranking.Bag is { } bag
        ? $"{RankingCount.Combinations(bag.Combinations, _culture)}, {NumberText(bag.Distinct)} with different stats, {(bag.Screen is { } screen ? ScreenText(screen) : $"{NumberText(bag.Simmed)} simmed against the gear worn.")}"
        : null;

    public IReadOnlyList<string> StageTexts => [.. Ranking.Result.Stages.Select((stage, i) =>
        $"{StageText(stage, i + 1)}: {RankingCount.Candidates(stage.Candidates, _culture)}, {NumberText(stage.Fights)} fights{(stage.SurvivorLimitReached ? $", the best {NumberText(stage.Survivors)} kept" : "")}.")];

    private string StageText(RankStageReport stage, int number)
    {
        var error = stage.TargetError is > 0 and var percent ? percent.ToString("0.##", _culture) : null;
        if (stage.Precision is { } precision) return $"{RankPrecisions.StageTextOf(precision)}{(error == null ? "" : $" (±{error}%)")}";
        return $"Stage {number}{(error == null ? "" : $", to {error}%")}";
    }

    public string? RoundsText => Ranking.Customizations is { } changes
        ? $"{RankingCount.Rounds(changes.Rounds, _culture)}. The gain of the whole change is from {NumberText(Base.Fights)} fights of the current build, apart from the fights of the rounds."
        : null;

    public string? CostText(CustomizationStep step) => step.Cost is { } cost ? CostText(cost) : null;

    public string CostText(CustomizationCost cost)
    {
        var parts = new List<string> { $"{NumberText(cost.Gold)} gold" };
        if (cost.EternalSouldust > 0) parts.Add($"{cost.EternalSouldust} Eternal Souldust");
        if (cost.EternalGodstone > 0) parts.Add($"{cost.EternalGodstone} Eternal Godstone");
        if (cost.EternalAether > 0) parts.Add($"{cost.EternalAether} Eternal Aether");
        return string.Join(", ", parts);
    }

    public static string RerollText(TreeReroll reroll) => reroll == TreeReroll.Necklace ? "Necklace attunement tree" : "Weapon attunement tree";

    public string NumberText(double value) => value.ToString("N0", _culture);

    public SimProfile ProfileOf(SimcProfile worn, RankingLine? line) =>
        new(line == null ? worn : worn with { Build = line.Row.Change.ApplyTo(worn.Build) }, Ranking.Settings with { Seeds = null });

    private bool IsBalance => Focus.Measure == RankMeasure.Balance;

    private RankingLine PickOf(RankingLine first) => IsBag && _preferFewestChanges
        ? RankingGroups.InOrderOfChanges(Lines.Where(l => l == first || l.TiesTheBest && Verdict(l.Result) > 0)).First()
        : first;

    public int PlaceOfCurrentBuildIn(IReadOnlyList<RankingLine> lines) => lines.TakeWhile(l => l.OverTheLimit == null && Gain(l.Result) > 0).Count();

    private string? LossText(IReadOnlyList<RankGain> gains) => gains.Where(g => g.Verdict < 0).Select(g => (RankGain?)g).FirstOrDefault() is { } loss ? LossOf(loss) : null;

    private string LossOf(RankGain loss) => $"{Unsigned(-loss.Percent)} {(RankFocus.LowerIsBetter(loss.Measure) ? "more" : "less")} {RankFocus.UnitOf(loss.Measure)}";

    private RankValue ValueOf(MeasuredMean value, RankMeasure measure) => new(RankFocus.UnitOf(measure), NumberText(value.Mean), NumberText(value.Margin));

    private static string ChangedText(int pieces) => $"{pieces} changed {(pieces == 1 ? "piece" : "pieces")}";

    public string TimeText(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Round(seconds));
        if (time.TotalHours >= 1) return $"{NumberText(Math.Floor(time.TotalHours))} h {time.Minutes} min";
        return time.TotalMinutes >= 1 ? $"{time.Minutes} min{(time.Seconds > 0 ? $" {time.Seconds} s" : "")}" : $"{seconds.ToString("0.#", _culture)} s";
    }

    private string OtherGainsText(RankRow row) => string.Concat(Focus.OtherMeasures.Select(m => GainOf(row, m) is { } gain
        ? $" {RankFocus.UnitOf(m)} gain {GainText(gain)} ± {MarginText(gain)}."
        : ""));

    private RankGain? GainOf(RankRow row, RankRow against, RankMeasure measure)
    {
        if (measure == Focus.Measure) return new(measure, PercentOf(RankComparison.Gain(measure, row, against), against), PercentOf(RankComparison.Margin(row, against), against));
        return RankGain.OfSide(measure, row, against);
    }

    private string DropTempersText => Ranking.Settings.DropTempers is { } tempers
        ? $"The drops have {RankingCount.Tempers(tempers, _culture)}, or their most."
        : "The drops have their most tempers.";

    private string ScreenText(ScreenCounts screen) =>
        $"{NumberText(screen.Sampled + screen.Checked)} simmed for a fit of {(IsBalance ? $"the {RankFocus.BalanceUnit}" : Unit)} to stats. The fit's error is {screen.ErrorPercent.ToString("0.00", _culture)}%. It picked {NumberText(screen.Picked)} to sim against the gear worn.";

    private string ModifiersText(IReadOnlyList<ModifierChange> changes) =>
        string.Join(", ", changes.Select(c => CustomizationNames.Counted(ModifierNames.Of(Worn.Hero, c.Modifier), c.Count)));

    private static double PercentOf(double amount, RankRow against) => RankGain.PercentOf(amount, against.Mean);

    private string Signed(double percent) => (percent >= 0 ? "+" : MinusSign) + Unsigned(Math.Abs(percent));

    private string Unsigned(double percent) => percent.ToString("0.00", _culture) + "%";
}
