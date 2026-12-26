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

    private readonly CultureInfo _culture;

    public RankingView(SavedRanking ranking, CharacterBuild worn, CultureInfo culture)
    {
        Ranking = ranking;
        Worn = worn;
        _culture = culture;
        Lines = RankingGroups.Lines(ranking, worn);
        Best = Lines.FirstOrDefault() is { } first && (IsCustomizations || Gain(first.Result) > 0) && (!IsBag || Verdict(first.Result) > 0) ? first : null;
        BestBuild = Best?.Row.Change.ApplyTo(worn);
        Ties = Best != null ? Lines.Count(l => l.TiesTheBest) : IsBag ? Lines.Count(l => RankComparison.Tie(l.Result, Base)) : 0;
        Better = Lines.Count(l => Verdict(l.Result) > 0);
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

    public string Unit => Ranking.Measure.ToString().ToUpperInvariant();

    public bool LowerIsBetter => Ranking.Measure == RankMeasure.Ehrps;

    public string? UnitTip => Ranking.Measure switch
    {
        RankMeasure.Ehrps => "External healing required a second. Lower is better.",
        RankMeasure.Hps => "The hero's healing and absorbs a second",
        _ => null,
    };

    public string BestText => Best?.Row.Label ?? (IsBag ? "the gear worn" : "nothing beat the current build");

    public string TiesLabel => IsBag && Best == null ? "Ties of the gear worn" : "Ties with the best";

    public string BetterText => $"{Better} of {NumberText(Lines.Count + Ranking.LeftOutRows)}";

    public string WornIsBestText => $"The gear worn is the best of the bag{(Ties > 0 ? $", with {Ties} {(Ties == 1 ? "tie" : "ties")} below" : "")}.";

    public string? LeftOutText => Ranking.LeftOutRows > 0
        ? $"The best {NumberText(Lines.Count)} rows are here. {NumberText(Ranking.LeftOutRows)} more ranked below them."
        : null;

    public IReadOnlyList<RankingGroup> Groups(RankingGrouping grouping) => Ranking.Kind switch
    {
        RankingKind.Droptimizer => RankingGroups.By(grouping, Lines, Ranking.Drops),
        RankingKind.BestInBag => RankingGroups.OfBag(Ranking, Lines),
        _ => [new RankingGroup(null, Lines)],
    };

    public double Gain(RankRow row) => RankComparison.Gain(Ranking.Measure, row, Base);

    public double Margin(RankRow row) => RankComparison.Margin(row, Base);

    public int Verdict(RankRow row) => RankComparison.Verdict(Ranking.Measure, row, Base);

    public double Percent(double amount) => PercentOf(amount, Base);

    public string GainText(RankRow row) => Signed(Percent(Gain(row)));

    public string MarginText(RankRow row) => Unsigned(Percent(Margin(row)));

    public string GainText(CustomizationStep step) => Signed(PercentOf(RankComparison.Gain(Ranking.Measure, step.After, step.Before), step.Before));

    public string MarginText(CustomizationStep step) => Unsigned(PercentOf(RankComparison.Margin(step.After, step.Before), step.Before));

    public string ExpectedGainText(DungeonGain gain) => Signed(Percent(gain.ExpectedGain));

    public string ChanceText(DungeonGain gain) =>
        (gain.Chance is > MostChanceShown and < 1 ? "> " : "") + (gain.Chance < 1 ? Math.Min(gain.Chance, MostChanceShown) : gain.Chance).ToString("0.#%", _culture);

    public string? NotOfferedText(DungeonGain gain) => gain.Offered ? null : $"not at {Ranking.Drops!.Run.Title}";

    public static string VerdictText(int verdict) => verdict switch { > 0 => "Better", < 0 => "Worse", _ => "Too close to call" };

    public string VerdictText(RankRow row) => VerdictText(Verdict(row));

    public string VerdictTip(RankRow row) =>
        $"{NumberText(row.Mean)} {Unit} against {NumberText(Base.Mean)}. Chance alone could move the difference by up to {NumberText(Margin(row))} {Unit} over {NumberText(row.Fights)} fights.";

    public string GroupText(RankingGroup group)
    {
        if (IsBag) return RankingCount.Combinations(group.Lines.Count, _culture);
        if (group.Lines.Count == 0) return "no candidate";
        var better = group.Lines.Count(l => Verdict(l.Result) > 0);
        return $"{GainText(group.Lines[0].Result)} best · {better} of {group.Lines.Count} better";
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
        $"Stage {i + 1}: {RankingCount.Candidates(stage.Candidates, _culture)}, {NumberText(stage.Fights)} fights{(stage.SurvivorLimitReached ? $", the best {NumberText(stage.Survivors)} kept" : "")}.")];

    public string? RoundsText => Ranking.Customizations is { } changes
        ? $"{RankingCount.Rounds(changes.Rounds, _culture)}. The gain of the whole change is from {NumberText(Base.Fights)} fights of the current build and other seeds than the rounds."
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

    public SimProfile ProfileOf(SimcProfile worn, RankingLine? line)
    {
        var profile = line == null ? worn : worn with { Build = line.Row.Change.ApplyTo(worn.Build) };
        return new(profile, Ranking.Settings.WithOverridesOf(profile.Build));
    }

    public IReadOnlyList<AppliedOverride> Overrides => Ranking.Result.Results.FirstOrDefault(r => r.CandidateId == null)?.Result.Overrides ?? [];

    private string DropTempersText => Ranking.Settings.DropTempers is { } tempers
        ? $"The drops have {RankingCount.Tempers(tempers, _culture)}, or their most."
        : "The drops have their most tempers.";

    private string ScreenText(ScreenCounts screen) =>
        $"{NumberText(screen.Sampled + screen.Checked)} simmed for a fit of {Unit} to stats. The fit's error is {screen.ErrorPercent.ToString("0.00", _culture)}%. It picked {NumberText(screen.Picked)} to sim against the gear worn.";

    private string ModifiersText(IReadOnlyList<ModifierChange> changes) =>
        string.Join(", ", changes.Select(c => CustomizationNames.Counted(ModifierNames.Of(Worn.Hero, c.Modifier), c.Count)));

    private static double PercentOf(double amount, RankRow against) => against.Mean > 0 ? amount / against.Mean * Percentage.PerFraction : 0;

    private string Signed(double percent) => (percent >= 0 ? "+" : MinusSign) + Unsigned(Math.Abs(percent));

    private string Unsigned(double percent) => percent.ToString("0.00", _culture) + "%";
}
