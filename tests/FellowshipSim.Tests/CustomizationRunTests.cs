using FellowshipSim.Core.Engine;
using System.Text.Json;
using FellowshipSim.Core;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Pages;

namespace FellowshipSim.Tests;

public class CustomizationRunTests
{
    private const int CritExpertise = 65, CritHaste = 66, CritSpirit = 67, ExpertiseHaste = 68, ExpertiseSpirit = 69, HasteSpirit = 70;

    private const int FlawlessRuby = 41, FlawlessTopaz = 51, SmallTopaz = 48;

    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;
    private static readonly SimSettings Settings = new(20, 20, DegreeOfParallelism: 4, Seed: 1);
    private static readonly Dictionary<Modifier, double> NoValues = [];

    private readonly RankingEngine _engine = new();

    public static TheoryData<string> Heroes => [.. Catalog.Heroes.Keys];

    private static Modifier Enchant(int id) => new(ModifierKind.StatEnchant, id);

    private static Dictionary<Modifier, double> SomeValues(string hero, int seed)
    {
        var random = new Random(seed);
        return BuildModifiers.Options(hero).Keys.ToDictionary(m => m, _ => random.NextDouble() * 10);
    }

    private static CharacterBuild Full(string hero)
    {
        var build = RankingFixture.Profile(hero).Build.WearingWholeGear();
        var full = new BuildChange(Modifiers: new BuildModifiers(build).ToFit(GearCapacity.Of(build), SomeValues(hero, 1), fill: true)).ApplyTo(build);
        Assert.Equal(EnchantSlots.TotalLimit(GearCapacity.Of(full)), new BuildModifiers(full).All().Values.Sum());
        return full;
    }

    private static double Score(CharacterBuild build, IReadOnlyDictionary<Modifier, double> values) =>
        1000 + new BuildModifiers(build).All().Sum(m => m.Value * values.GetValueOrDefault(m.Key));

    private Task<CustomizationResult> Run(SimcProfile profile, CustomizationOptions? options = null, IProgress<RankingProgress>? progress = null, CancellationToken ct = default, RankFocus? focus = null) =>
        CustomizationRun.RunAsync(_engine, profile, Settings, options ?? CustomizationOptions.Every, progress: progress, ct: ct, focus: focus);

    private static CustomizationOptions Only(params CustomizationKind[] kinds) => new(kinds.ToHashSet());

    private static IEnumerable<CustomizationKind> KindsOf(BuildChange change)
    {
        if (change.SocketedGemIds != null) yield return CustomizationKind.Gems;
        if (change.ProtectiveEnchantIds != null) yield return CustomizationKind.ProtectiveEnchants;
        foreach (var (modifier, _) in change.Modifiers ?? []) yield return CustomizationKinds.Of(modifier.Kind);
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void A_Build_With_Every_Slot_Filled_Has_Candidates_Of_Every_Kind(string hero)
    {
        var build = Full(hero);
        foreach (var values in new[] { NoValues, SomeValues(hero, 1), SomeValues(hero, 2) })
        {
            var changes = CustomizationCandidates.Of(build, CustomizationOptions.Every, values);
            Assert.Equal(CustomizationKinds.All.Order(), changes.SelectMany(KindsOf).Distinct().Order());
            foreach (var kind in CustomizationKinds.All.Where(k => CustomizationKinds.ModifierKindOf(k) != null))
            {
                Assert.Contains(changes, c => c.Modifiers?.Any(m => m.Count > 0 && CustomizationKinds.Of(m.Modifier.Kind) == kind) == true);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public async Task Every_Build_Of_Every_Round_Fits_Its_Capacity_And_Its_Most_Ranks(string hero)
    {
        var profile = RankingFixture.Profile(hero) with { Build = Full(hero) };
        var values = SomeValues(hero, 3);
        _engine.ScoreOf = b => Score(b, values);
        await Run(profile, CustomizationOptions.Every with { MostRounds = 6 });
        var rounds = _engine.Requests.Where(r => r.Options.Stages.Count > 1).ToList();
        Assert.Equal(6, rounds.Count);
        var most = BuildModifiers.Options(hero);
        foreach (var build in rounds.SelectMany(r => r.Candidates.Select(c => c.Change.ApplyTo(r.Base.Build))))
        {
            var modifiers = new BuildModifiers(build);
            Assert.True(modifiers.Fits(GearCapacity.Of(build)));
            Assert.All(modifiers.All(), m => Assert.InRange(m.Value, 1, most[m.Key]));
            Assert.InRange(modifiers.Used(EnchantSlot.Protective), 0, 3);
            Assert.InRange(build.SocketedGemIds.Count, 0, 4);
        }
    }

    [Fact]
    public async Task Rime_With_Her_Worst_Stat_Enchants_Gets_The_Value_Of_The_Original_Back()
    {
        var original = RankingFixture.Profile("Rime");
        var values = new Dictionary<Modifier, double>
        {
            [Enchant(CritExpertise)] = 1.5, [Enchant(CritHaste)] = 2.9, [Enchant(CritSpirit)] = 1.2,
            [Enchant(ExpertiseHaste)] = 2.6, [Enchant(ExpertiseSpirit)] = 1.1, [Enchant(HasteSpirit)] = 0.8,
        };
        _engine.ScoreOf = b => Score(b, values);
        var worst = original with
        {
            Build = new BuildChange(Modifiers: [new(Enchant(CritHaste), -15), new(Enchant(ExpertiseHaste), -3), new(Enchant(HasteSpirit), 17), new(Enchant(ExpertiseSpirit), 1)]).ApplyTo(original.Build),
        };
        var result = await Run(worst, Only(CustomizationKind.StatEnchants));
        Assert.True(Score(result.Best, values) >= Score(original.Build, values));
        Assert.False(result.Steps.RoundLimitReached);
        Assert.All(result.Steps.Steps, s => Assert.True(s.After.Mean > s.Before.Mean));
        Assert.Equal(new CustomizationCost(17_000, 17, 0, 0), result.Steps.Cost);
    }

    [Fact]
    public void Eighteen_Of_One_Stat_Enchant_Are_One_More_Than_The_Gear_And_The_Weapon_Tree_Hold()
    {
        var build = RankingFixture.Profile("Rime").Build;
        var one = new BuildChange(Modifiers: [new(Enchant(ExpertiseHaste), -3), new(Enchant(CritHaste), 3)]).ApplyTo(build);
        Assert.Equal(CustomizationRun.OverCapacityProblem, CustomizationRun.ProblemOf(one, CustomizationOptions.Every));
        var two = new BuildChange(Modifiers: [new(Enchant(ExpertiseHaste), -2), new(Enchant(CritHaste), 2)]).ApplyTo(build);
        Assert.Null(CustomizationRun.ProblemOf(two, CustomizationOptions.Every));
    }

    [Theory]
    [InlineData(CustomizationKind.Gems)]
    [InlineData(CustomizationKind.StatEnchants, CustomizationKind.Aspects)]
    [InlineData(CustomizationKind.GemPower, CustomizationKind.Glyphs)]
    [InlineData(CustomizationKind.Sigils)]
    [InlineData(CustomizationKind.ProtectiveEnchants)]
    public async Task Kinds_Left_Unchecked_Stay_As_They_Were(params CustomizationKind[] kinds)
    {
        var profile = RankingFixture.Profile("Rime") with { Build = Full("Rime") };
        var values = SomeValues("Rime", 4);
        _engine.ScoreOf = b => Score(b, values) + b.SocketedGemIds.Sum(id => id) + CustomizationDifference.ProtectiveEnchantsOf(b).Sum();
        var result = await Run(profile, Only(kinds));
        Assert.NotEmpty(result.Steps.Steps);
        var difference = CustomizationDifference.Of(result.Base.Build, result.Best);
        Assert.All(difference.Removed.Concat(difference.Added), c => Assert.Contains(c.Kind, kinds));
        Assert.All(_engine.Requests.SelectMany(r => r.Candidates).SelectMany(c => KindsOf(c.Change)), k => Assert.Contains(k, kinds));
    }

    [Fact]
    public void Gem_Power_Bonuses_Move_Together_To_A_Colors_Next_Threshold()
    {
        var build = RankingFixture.Profile("Rime").Build;
        var moves = CustomizationCandidates.Of(build, Only(CustomizationKind.GemPower), NoValues).Select(c => c.Modifiers!).ToList();
        var sapphire = moves.Single(m => m.Any(c => c.Count > 0 && c.Modifier.Id == (int)GemColor.Sapphire));
        Assert.Equal([new(new(ModifierKind.GemPower, (int)GemColor.Emerald), -1), new(new(ModifierKind.GemPower, (int)GemColor.Sapphire), 1)], sapphire);
        var topaz = moves.Single(m => m.Any(c => c.Count > 1 && c.Modifier.Id == (int)GemColor.Topaz));
        var gem = Gem.Create(GemColor.Topaz);
        var count = topaz.Single(c => c.Count > 0).Count;
        Assert.InRange(count, 2, 4);
        var multiplier = 1 + (new UI.Build.BuildEditor(build).SheetGem(GemColor.Topaz) / 500 - 1);
        Assert.True(gem.LevelAt((500 + count * 100) * multiplier) > gem.LevelAt(500 * multiplier));
        Assert.Equal(gem.LevelAt(500 * multiplier), gem.LevelAt((500 + (count - 1) * 100) * multiplier));
    }

    [Fact]
    public void A_Change_On_Gear_Has_A_Cost_And_A_Change_Only_The_Trees_Can_Hold_Is_A_Random_Reroll()
    {
        var build = RankingFixture.Profile("Rime").Build;
        var enchants = new BuildChange(Modifiers: [new(Enchant(CritHaste), -1), new(Enchant(CritSpirit), 1)]).ApplyTo(build);
        Assert.Equal(TreeReroll.None, TreeRerolls.Of(build, enchants));

        var protective = CustomizationCandidates.Of(build, Only(CustomizationKind.ProtectiveEnchants), NoValues);
        Assert.Equal(24, protective.Count);
        Assert.All(protective, c => Assert.Equal(TreeReroll.Necklace, TreeRerolls.Of(build, c.ApplyTo(build))));

        var enchantLimit = 26;
        var full = BuildModifiersOf(build, new Dictionary<Modifier, int>
        {
            [Enchant(CritHaste)] = enchantLimit - 1, [Enchant(ExpertiseHaste)] = 1, [Enchant(CritExpertise)] = 1, [Enchant(CritSpirit)] = 1,
        });
        var swapped = new BuildChange(Modifiers: [new(Enchant(ExpertiseHaste), -1), new(Enchant(HasteSpirit), 1)]).ApplyTo(full);
        Assert.Equal(TreeReroll.None, TreeRerolls.Of(full, swapped));
        var fewer = BuildModifiersOf(build, new Dictionary<Modifier, int> { [Enchant(CritHaste)] = enchantLimit, [Enchant(ExpertiseHaste)] = 2 });
        Assert.True(new BuildModifiers(fewer).Fits(GearCapacity.Of(fewer)));
        var first = BuildModifiersOf(build, new Dictionary<Modifier, int> { [Enchant(CritHaste)] = enchantLimit + 1, [Enchant(ExpertiseHaste)] = 1 });
        var second = BuildModifiersOf(build, new Dictionary<Modifier, int> { [Enchant(CritHaste)] = enchantLimit + 1, [Enchant(CritSpirit)] = 1 });
        Assert.True(new BuildModifiers(second).Fits(GearCapacity.Of(second)));
        Assert.Equal(TreeReroll.Weapon, TreeRerolls.Of(first, second));
    }

    private static CharacterBuild BuildModifiersOf(CharacterBuild build, IReadOnlyDictionary<Modifier, int> counts) =>
        new BuildChange(Modifiers: [.. new BuildModifiers(build).All().Select(m => new ModifierChange(m.Key, -m.Value)), .. counts.Select(c => new ModifierChange(c.Key, c.Value))]).ApplyTo(build);

    [Fact]
    public void A_Mastery_Recipe_Of_DT_DynamicHeroItemCraftingRecipes_Is_1000_Gold_And_1_Eternal_Currency_And_A_Gem_Transmutation_100_Gold_And_1_Eternal_Aether()
    {
        CustomizationCost Of(CustomizationKind kind, int count) => CustomizationCost.Of([new CustomizationCount(kind, 1, count)]);
        Assert.Equal(new CustomizationCost(2000, 2, 0, 0), Of(CustomizationKind.StatEnchants, 2));
        Assert.Equal(new CustomizationCost(1000, 1, 0, 0), Of(CustomizationKind.Glyphs, 1));
        Assert.Equal(new CustomizationCost(1000, 0, 1, 0), Of(CustomizationKind.Sigils, 1));
        Assert.Equal(new CustomizationCost(1000, 0, 1, 0), Of(CustomizationKind.Aspects, 1));
        Assert.Equal(new CustomizationCost(3000, 0, 0, 3), Of(CustomizationKind.GemPower, 3));
        Assert.Equal(new CustomizationCost(100, 0, 0, 1), Of(CustomizationKind.Gems, 1));
    }

    [Fact]
    public async Task Each_Socket_Has_The_Tier_Picked_And_An_Empty_Socket_Gets_A_Gem_Of_Its_Tier()
    {
        var profile = RankingFixture.Profile("Rime");
        profile.Build.SocketedGemIds.RemoveAt(3);
        profile.Build.RecountGemPower();
        Assert.Equal(15, CustomizationCandidates.Of(profile.Build, Only(CustomizationKind.Gems), NoValues).Count);
        _engine.ScoreOf = b => 1000 + b.SocketedGemIds.Count(id => id == FlawlessRuby) + b.SocketedGemIds.Count;
        var tiers = Only(CustomizationKind.Gems) with { GemTiers = [150, null, null, 500] };
        var result = await Run(profile, tiers);
        Assert.Equal(SmallTopaz, result.Base.Build.SocketedGemIds[0]);
        Assert.Equal(4, result.Best.SocketedGemIds.Count);
        Assert.Equal(150, GemItem.Find(result.Best.SocketedGemIds[0])!.Power);
        Assert.Equal(3, result.Best.SocketedGemIds.Count(id => id == FlawlessRuby));
        Assert.Contains(CustomizationResult.GemTiersNote, result.ToSaved().Notes);

        var kept = await Run(profile, tiers with { GemTiers = null });
        Assert.Equal(FlawlessTopaz, kept.Base.Build.SocketedGemIds[0]);
        Assert.Equal(3, kept.Best.SocketedGemIds.Count);
        Assert.Empty(kept.ToSaved().Notes);
    }

    [Fact]
    public async Task A_Run_Ends_When_No_Change_Is_Above_The_Margins_Or_At_Its_Most_Rounds()
    {
        var profile = RankingFixture.Profile("Rime");
        _engine.ScoreOf = _ => 1000;
        var none = await Run(profile);
        Assert.Empty(none.Steps.Steps);
        Assert.Equal(1, none.Steps.Rounds);
        Assert.Empty(none.ToSaved().Rows);
        Assert.Null(Assert.Single(none.Result.Results).CandidateId);

        var values = SomeValues("Rime", 5);
        _engine.ScoreOf = b => Score(b, values);
        var progress = new Fractions();
        var two = await Run(profile, CustomizationOptions.Every with { MostRounds = 2 }, progress);
        Assert.True(two.Steps.RoundLimitReached);
        Assert.Equal(2, two.Steps.Steps.Count);
        Assert.Equal("The run ended at its 2 rounds. Load the best build and run again to find more.", Assert.Single(two.ToSaved().Notes));
        Assert.Equal(progress.Values.Order(), progress.Values);
        Assert.InRange(progress.Values[^1], 0.99, 1);
    }

    [Fact]
    public async Task The_Whole_Gain_Is_From_A_Sim_Of_The_First_And_Last_Build_At_The_Last_Stages_Error_And_Its_Own_Fights()
    {
        var values = SomeValues("Rime", 6);
        _engine.ScoreOf = b => Score(b, values);
        var result = await Run(RankingFixture.Profile("Rime"), CustomizationOptions.Every with { MostRounds = 3 });
        var final = _engine.Requests[^1];
        Assert.Equal(0.05, Assert.Single(final.Options.Stages).TargetError);
        Assert.Equal(RunPart.WholeGain, final.Settings.Seeds!.Value.Part);
        Assert.Equal(CustomizationDifference.All(result.Best), CustomizationDifference.All(Assert.Single(final.Candidates).Change.ApplyTo(final.Base.Build)));
        Assert.Equal(Score(result.Best, values), Assert.Single(result.Result.Rows).Mean, 6);
        Assert.Equal(result.Best.GemPower, final.Candidates[0].Change.ApplyTo(final.Base.Build).GemPower);
    }

    [Fact]
    public async Task A_Tanks_Best_Change_Lowers_Its_Ehrps()
    {
        var values = SomeValues("Helena", 7);
        _engine.ScoreOf = b => 2000 - Score(b, values);
        var result = await Run(RankingFixture.Profile("Helena"), CustomizationOptions.Every with { MostRounds = 2 }, focus: new(RankMeasure.Ehrps, RankMeasure.Ehrps));
        Assert.Equal(RankMeasure.Ehrps, result.Focus.Measure);
        Assert.Equal(2, result.Steps.Steps.Count);
        Assert.All(result.Steps.Steps, s => Assert.True(s.After.Mean < s.Before.Mean));
    }

    [Fact]
    public async Task A_Saved_Result_Round_Trips_And_Loads_The_Best_Build()
    {
        var values = SomeValues("Rime", 8);
        _engine.ScoreOf = b => Score(b, values) + b.SocketedGemIds.Sum() + CustomizationDifference.ProtectiveEnchantsOf(b).Sum() / 10.0;
        var result = await Run(RankingFixture.Profile("Rime"));
        var saved = result.ToSaved();
        Assert.Equal(JsonSerializer.Serialize(saved, Web), JsonSerializer.Serialize(JsonSerializer.Deserialize<SavedRanking>(JsonSerializer.Serialize(saved, Web), Web), Web));
        var state = new SimPageState();
        Assert.True(state.LoadSim(new SimProfile(result.Base with { Build = Assert.Single(saved.Rows).Change.ApplyTo(result.Base.Build) }, result.Settings).Format()));
        Assert.Equal(CustomizationDifference.All(result.Best), CustomizationDifference.All(state.Build));
    }

    [Fact]
    public async Task A_Run_With_The_Real_Engine_Sims_Rounds_And_Cancels_In_Each_Step()
    {
        var profile = RankingFixture.Profile("Rime");
        var options = new RankOptions([new(5, 100, 6), new(2, 200, int.MaxValue)], new(RankMeasure.Dps), 1);
        var customizations = Only(CustomizationKind.Aspects) with { MostRounds = 2 };
        var result = await CustomizationRun.RunAsync(new LocalSimEngine(), profile, Settings, customizations, options);
        Assert.True(result.Result.Base.Mean > 0);
        foreach (var step in new[] { RankingStep.ModifierValues, RankingStep.Candidates, RankingStep.WholeGain })
        {
            using var cancel = new CancellationTokenSource();
            var progress = new CancelAt(step, cancel);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                CustomizationRun.RunAsync(new LocalSimEngine(), profile, Settings, customizations, options, progress, cancel.Token));
        }
    }

    [Fact]
    public async Task A_Build_With_Nothing_To_Change_Is_An_Error()
    {
        Assert.Equal(DroptimizerRun.NoGearProblem, (await Assert.ThrowsAsync<SimEngineException>(() => Run(SimcProfile.Parse("rime=\"x\"\n")))).Message);
        var profile = RankingFixture.Profile("Rime");
        Assert.Equal(CustomizationRun.NoKindsProblem, (await Assert.ThrowsAsync<SimEngineException>(() => Run(profile, Only()))).Message);
        profile.Build.SocketedGemIds.Clear();
        Assert.Equal(CustomizationRun.NoCandidatesProblem, CustomizationRun.ProblemOf(profile.Build, Only(CustomizationKind.Gems)));
        profile.Build.GearGemBonuses.Clear();
        Assert.True(CustomizationCandidates.HasUnsourcedGemPower(profile.Build));
        Assert.Equal(CustomizationRun.NoCandidatesProblem, CustomizationRun.ProblemOf(profile.Build, Only(CustomizationKind.Gems, CustomizationKind.GemPower)));
    }

    [Fact]
    public void The_Page_Keeps_The_Kinds_And_Tiers_Until_Another_Hero_Is_Built()
    {
        var state = new SimPageState();
        Assert.Equal(DroptimizerRun.NoGearProblem, state.CustomizationProblem);
        state.UseBuild(RankingFixture.Profile("Rime").Build);
        Assert.Null(state.CustomizationProblem);
        Assert.Equal(CustomizationKinds.All, state.CustomizationKinds);
        Assert.Equal(20, state.CustomizationOptions.MostRounds);
        state.LeftOutKinds.Add(CustomizationKind.Glyphs);
        state.GemTiers[2] = 350;
        state.UseBuild(RankingFixture.Profile("Rime").Build);
        Assert.Equal([CustomizationKind.Glyphs], state.LeftOutKinds);
        Assert.Equal([null, null, 350, null], state.CustomizationOptions.GemTiers!);
        state.UseBuild(RankingFixture.Profile("Mara").Build);
        Assert.Empty(state.LeftOutKinds);
        Assert.All(state.GemTiers, Assert.Null);
    }

    private sealed class CancelAt(RankingStep step, CancellationTokenSource cancel) : IProgress<RankingProgress>
    {
        public void Report(RankingProgress value)
        {
            if (value.Step == step) cancel.Cancel();
        }
    }

    private sealed class Fractions : IProgress<RankingProgress>
    {
        public List<double> Values { get; } = [];

        public void Report(RankingProgress value)
        {
            lock (Values) Values.Add(value.Fraction);
        }
    }
}
