using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;
using FellowshipSim.Core.Import;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class MaraTalentSmokeTests(ITestOutputHelper output)
{
    private const string Apl = """
        actions+=/attack
        actions+=/matriarch_macabre
        actions+=/macabre_stratagem
        actions+=/final_stratagem
        actions+=/maiden_of_death
        actions+=/sahrils_wrath
        actions+=/brooding_shadows,if=combo_points=0
        actions+=/stealth_skittering_blades,if=active_enemies>=3
        actions+=/widows_bite,if=buff.brooding_shadows.up
        actions+=/stealth_backstab
        actions+=/hemorrhaging_strike,if=combo_points>=6&dot.hemorrhage.refreshable&(active_enemies<3|buff.maiden_of_death.up)
        actions+=/arachnid_assault,if=combo_points>=6&active_enemies>=3
        actions+=/queens_fang,if=combo_points>=6
        actions+=/widows_bite,if=energy<170
        actions+=/skittering_blades,if=active_enemies>=3
        actions+=/backstab
        """;

    private static readonly int[] BaseTalents =
    [
        SinnersPride.TalentId, AssassinsGuile.TalentId, FeedTheQueen.TalentId, Malevolence.TalentId, DeadlyScheme.TalentId,
        VenomousDelight.TalentId, MacabreStratagemTalent.TalentId,
    ];

    [Theory]
    [InlineData(1)]
    public void Base_Build_Deals_Damage_With_Every_Ability_It_Uses(int targets)
    {
        var (result, _, gained) = Run(BaseTalents, targets);
        output.WriteLine($"{targets} target(s): {result.MeanDps:N0} DPS");
        foreach (var (name, dps) in result.AbilityDpsBreakdown.OrderByDescending(kv => kv.Value)) output.WriteLine($"  {name,-36} {dps,10:N0}");
        foreach (var (name, count) in gained.OrderByDescending(kv => kv.Value)) output.WriteLine($"  aura {name,-31} {count,10:N0}");
        Assert.True(result.AbilityDpsBreakdown.GetValueOrDefault(targets == 1 ? QueensFang.AbilityName : ArachnidAssault.AbilityName) > 0);
        Assert.True(result.AbilityDpsBreakdown.GetValueOrDefault(Attack.AbilityName) > 0);
    }

    [Fact]
    public void Every_Talent_In_Maras_Tree_Is_Modeled()
    {
        Assert.Equal(18, Mara.TalentTree.Length);
        foreach (var slot in Mara.TalentTree) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, hero, _) = Run(Mara.TalentTree.Select(s => s.TalentId), 1, iterations: 1);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
    }

    [Theory]
    [InlineData(false, 4.0)]
    [InlineData(true, 4.0 + TheTower.IncreasedDurationInSeconds)]
    public void Shadow_Ward_Lasts_Its_Duration_And_Waits_For_Its_Cooldown(bool theTower, double seconds)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mara_character.json")))!;
        if (theTower) build.Augmentations.Add(new BuildEntry(TheTower.ProtectiveEnchantId));
        var hero = HeroImporter.Import(build);
        var gains = new List<double>();
        var ends = new List<double>();
        hero.Auras.OnGained += (aura, _, now) => { if (aura.Id == ShadowWard.Buff.Id) gains.Add(now.TotalSeconds); };
        hero.Auras.OnRemoved += (aura, now) => { if (aura.Id == ShadowWard.Buff.Id) ends.Add(now.TotalSeconds); };

        new MonteCarloSimulator(() => hero, AplParser.ParseScript("actions+=/shadow_ward\nactions+=/backstab"))
            .Run(SimTime.FromSeconds(100), 1, 1, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));

        Assert.True(gains.Count >= 2, $"Shadow Ward was gained {gains.Count} times");
        Assert.Equal(seconds + AuraContainer.ExpiryLagSeconds, ends[0] - gains[0], 2);
        var cooldown = 30.0 * (1.0 - hero.Stats.CooldownReductionPct);
        Assert.InRange(gains[1] - gains[0], cooldown / hero.CooldownRate(hero.GetAbility<ShadowWard>()!, SimTime.Zero) - 0.01, cooldown + 1.5);
    }

    [Fact]
    public void Web_Crack_Stuns_For_Its_Duration_And_Waits_For_Its_Cooldown()
    {
        var hero = HeroImporter.Import(System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mara_character.json")))!);
        var casts = new List<double>();
        var stunEnds = new List<double>();
        hero.OnCastCompleted += (ability, target, now) =>
        {
            if (ability is not WebCrack) return;
            casts.Add(now.TotalSeconds);
            stunEnds.Add(target!.Auras.Active(now).Single(a => a.Id == WebCrack.Stun.Id).ExpiresAt.TotalSeconds);
        };

        new MonteCarloSimulator(() => hero, AplParser.ParseScript("actions+=/web_crack\nactions+=/backstab"))
            .Run(SimTime.FromSeconds(60), 1, 1, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));

        Assert.True(casts.Count >= 2, $"Web Crack was cast {casts.Count} times");
        Assert.Equal(WebCrack.StunSeconds + AuraContainer.ExpiryLagSeconds, stunEnds[0] - casts[0], 2);
        var cooldown = 24.0 * (1.0 - hero.Stats.CooldownReductionPct);
        Assert.InRange(casts[1] - casts[0], cooldown / hero.CooldownRate(hero.GetAbility<WebCrack>()!, SimTime.Zero) - 0.01, cooldown + 1.5);
    }

    [Fact]
    public void Brooding_Shadows_Spends_No_Charge_When_An_Attack_Ends_Stealth_Out_Of_Combat()
    {
        var hero = HeroImporter.Import(System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mara_character.json")))!);
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var target = ctx.GetOrSpawnEnemy(1, 1);
        target.Demise(ctx);
        var stealth = hero.GetAbility<BroodingShadows>()!;
        Assert.Empty(ctx.ActiveEnemies);

        stealth.Execute(ctx, target);
        hero.GetAbility<StealthBackstab>()!.Execute(ctx, target);

        Assert.False(hero.Auras.HasAura(BroodingShadows.Stealth, ctx.CurrentTime));
        Assert.Equal(2, hero.CooldownOf(stealth).ChargesAt(ctx.CurrentTime));
    }

    [Fact]
    public void Brooding_Shadows_Waits_Out_Its_Padding_Cooldown()
    {
        var hero = HeroImporter.Import(System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mara_character.json")))!);
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var stealth = hero.GetAbility<BroodingShadows>()!;

        stealth.Execute(ctx, new EnemyTarget(1) { MaxHealth = 100, CurrentHealth = 100 });

        Assert.False(stealth.CanCast(ctx));
        Assert.Equal(0.7 / (1.0 + hero.GetHaste(ctx.CurrentTime)), stealth.NextCastChange(ctx).TotalSeconds, 3);
    }

    [Fact]
    public void Deadly_Scheme_Active_Is_Readable_In_An_Action_List()
    {
        const string apl = """
            actions+=/widows_bite,if=buff.deadly_scheme_active.up
            actions+=/queens_fang,if=combo_points>=6
            actions+=/backstab
            """;

        var (with, _, _) = Run(BaseTalents, 1, apl: apl);
        var (without, _, _) = Run(BaseTalents.Where(t => t != DeadlyScheme.TalentId), 1, apl: apl);

        Assert.True(with.AbilityDpsBreakdown.GetValueOrDefault("Widow's Bite") > 0, "Widow's Bite never cast under Deadly Scheme: Active");
        Assert.Equal(0, without.AbilityDpsBreakdown.GetValueOrDefault("Widow's Bite"));
    }

    [Fact]
    public void Stalker_Step_Has_Two_Charges_On_One_Recharge_And_Keeps_Stealth()
    {
        var hero = HeroImporter.Import(System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mara_character.json")))!);
        var casts = new List<double>();
        var stealthKept = true;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is not StalkerStep) return;
            casts.Add(now.TotalSeconds);
            Assert.True(hero.Auras.HasAura(StalkerStep.Buff, now));
            stealthKept &= hero.Auras.HasAura(BroodingShadows.Stealth, now) || casts.Count > 1;
        };

        new MonteCarloSimulator(() => hero, AplParser.ParseScript("actions+=/brooding_shadows\nactions+=/stalker_step\nactions+=/hemorrhaging_strike"))
            .Run(SimTime.FromSeconds(60), 1, 1, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));

        Assert.True(casts.Count >= 3, $"Stalker Step was cast {casts.Count} times");
        Assert.True(stealthKept, "Stalker Step ended Stealth");
        Assert.InRange(casts[1] - casts[0], 0, 0.5);
        var recharge = 15.0 * (1.0 - hero.Stats.CooldownReductionPct);
        Assert.InRange(casts[2] - casts[0], recharge / hero.CooldownRate(hero.GetAbility<StalkerStep>()!, SimTime.Zero) - 0.01, recharge + 1.5);
    }

    private const string EnergyGained = "energy gained";

    private static TalentSmokeRun Run(IEnumerable<int> talentIds, int targets,
        int iterations = 10, int? legendaryItemId = null, string apl = Apl)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mara_character.json")))!;
        build.Talents = talentIds.ToList();
        build.LegendaryItemIds = legendaryItemId is { } id ? [id] : [];
        var hero = HeroImporter.Import(build);
        var gained = new Dictionary<string, int>();
        hero.Auras.OnGained += (aura, _, _) => gained[aura.Def.Name] = gained.GetValueOrDefault(aura.Def.Name) + 1;
        hero.OnResourceGained += (resource, amount, _, _) =>
        {
            if (resource == Mara.Energy) gained[EnergyGained] = gained.GetValueOrDefault(EnergyGained) + (int)amount;
        };
        hero.OnResourceOverflow += (resource, amount, _) =>
        {
            if (resource == Mara.Energy) gained[EnergyGained] = gained.GetValueOrDefault(EnergyGained) + (int)amount;
        };
        var result = new MonteCarloSimulator(() => hero, AplParser.ParseScript(apl))
            .Run(SimTime.FromSeconds(300), iterations, targets, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));
        return new(result, hero, gained);
    }
}
