using System.Diagnostics;
using System.Globalization;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Cli;

public sealed record RankingOptions(RankingKind Kind, DungeonRun Run, IReadOnlyList<string>? From, IReadOnlySet<int> LeftOut, IReadOnlySet<GearSlot> Locked,
    CustomizationOptions Customizations, int? Candidates, string? Focus = null, double? LossLimit = null)
{
    public static CandidateLimits Limits => CandidateLimits.Desktop;

    public int CandidateLimitFor(SimProfile sim) => Candidates ?? Limits.For(FocusFor(sim));

    public RankFocus FocusFor(SimProfile sim)
    {
        var hero = sim.Profile.Build.Hero;
        if (Focus == null) return RankFocus.DefaultOf(hero, sim.Settings);
        var focuses = RankFocus.AllOf(hero, sim.Settings);
        return CliNames.Find(focuses, NameOf, Focus)
            ?? throw new CliUsageException($"--focus of this {hero} sim is {string.Join(", ", focuses.Select(NameOf))}, not '{Focus}'.");
    }

    public static string BalanceName => nameof(RankMeasure.Balance).ToLowerInvariant();

    public double? LossLimitFor(SimProfile sim)
    {
        if (LossLimit is not { } limit || Engine.Ranking.LossLimit.AppliesTo(FocusFor(sim))) return LossLimit;
        throw new CliUsageException($"--loss-limit {limit.ToString(CultureInfo.InvariantCulture)} is for the {BalanceName} focus, and this {sim.Profile.Build.Hero} sim has the {NameOf(FocusFor(sim))} focus alone: a tank or a healer has {BalanceName} with incoming damage.");
    }

    public static string NameOf(RankFocus focus) => focus.Name.ToLowerInvariant();

    public RankingTotal? TotalFor(SimProfile sim)
    {
        var (profile, settings, _) = sim;
        var build = profile.Build;
        if (build.Gear.Count == 0) return null;
        long? count = Kind switch
        {
            RankingKind.Droptimizer => DropCandidates.For(build, Run, DungeonsFor(build.Hero), settings.DropTempers, settings.MaxLegendaries, new Dictionary<Modifier, double>()).Rows.Count,
            RankingKind.BestInBag => build.Bag.Count == 0 ? null : BagCombinations.Count(PicksFor(sim).SelectionOf(build.WearingWholeGear(), settings.MaxLegendaries)),
            _ => CustomizationRun.ProblemOf(build, Customizations) == null ? CustomizationRun.CandidatesOf(CustomizationRun.StartOf(build, Customizations), Customizations) : null,
        };
        return count is { } total ? new RankingTotal(Kind, total, CandidateLimitFor(sim)) : null;
    }

    public static IReadOnlyList<string> LinesOf(RankingTotal total)
    {
        if (total.IsAboveTheMost) return [];
        var culture = CultureInfo.InvariantCulture;
        return
        [
            $"{total.Text(culture)} to rank.",
            .. total.HasWarning ? [total.WarningText(culture)] : Array.Empty<string>(),
            .. total.HasSample ? [total.SampleText(culture)] : Array.Empty<string>(),
        ];
    }

    public async Task<RankedBuild> RunAsync(ISimEngine engine, SimProfile sim, IProgress<RankingProgress>? progress = null, CancellationToken ct = default)
    {
        var (profile, settings, _) = sim;
        var (focus, limit) = (FocusFor(sim), LossLimitFor(sim));
        var clock = Stopwatch.StartNew();
        var ranked = Kind switch
        {
            RankingKind.Droptimizer => RankedBuild.Of(await DroptimizerRun.RunAsync(engine, profile, settings, Run, DungeonsFor(profile.Build.Hero), focus: focus, lossLimit: limit, progress: progress, ct: ct)),
            RankingKind.BestInBag => RankedBuild.Of(await BestInBagRun.RunAsync(engine, profile, settings, PicksFor(sim), CandidateLimitFor(sim), focus: focus, lossLimit: limit, progress: progress, ct: ct)),
            _ => RankedBuild.Of(await CustomizationRun.RunAsync(engine, profile, settings, Customizations, focus: focus, lossLimit: limit, progress: progress, ct: ct)),
        };
        return ranked.WithDetails(clock.Elapsed);
    }

    public IReadOnlyList<string> DungeonsFor(string hero)
    {
        if (From == null) return Run.OfferedTo(hero);
        var dungeons = GearItem.DungeonsOf(hero);
        if (From.Except(dungeons).FirstOrDefault() is { } other)
        {
            throw new CliUsageException($"--from is a dungeon with items of {hero} ({string.Join(", ", dungeons)}), not '{other}'.");
        }
        return [.. dungeons.Where(From.Contains)];
    }

    public BagPicks PicksFor(SimProfile sim)
    {
        var build = sim.Profile.Build;
        if (LeftOut.Count == 0 || build.Bag.Count == 0) return new BagPicks(LeftOut, Locked);
        var items = BagPicks.Every.SelectionOf(build, sim.Settings.MaxLegendaries).Options.Values.SelectMany(o => o).Select(p => p.ItemId).ToHashSet();
        if (LeftOut.Except(items).Select(id => (int?)id).FirstOrDefault() is { } other)
        {
            throw new CliUsageException($"--leave-out is an item of the bag or the gear worn ({string.Join(", ", items.Order().Select(id => $"{id} {GearItem.Find(build.Hero, id)?.Name}"))}), not {other}.");
        }
        return new BagPicks(LeftOut, Locked);
    }
}
