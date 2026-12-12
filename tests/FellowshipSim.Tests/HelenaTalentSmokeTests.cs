using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class HelenaTalentSmokeTests(ITestOutputHelper output)
{
    private const string Apl = """
        actions+=/attack
        actions+=/siegebreaker
        actions+=/hold_the_line,if=cooldown.shield_slam.charges=0
        actions+=/shields_up
        actions+=/fated_strike
        actions+=/shockwave
        actions+=/shield_slam
        actions+=/shield_throw
        actions+=/sweeping_strike
        actions+=/power_strike
        actions+=/charge
        actions+=/measured_strike
        """;

    private static readonly int[] BaseTalents =
    [
        MartialCommand.TalentId, GleamingShield.TalentId, FrontLineDefender.TalentId, GreaterShockwave.TalentId,
        HighCommand.TalentId, GuardedVeteran.TalentId,
    ];

    [Theory]
    [InlineData(SwordAndBoard.TalentId, "aura:Empowered Shield Slam")]
    [InlineData(Aftershock.TalentId, "damage:Shockwave")]
    [InlineData(Defiance.TalentId, "aura:Defiance")]
    [InlineData(SkullCracker.TalentId, "damage:Shield Throw")]
    [InlineData(SharpenedBlade.TalentId, "damage:Power Strike")]
    public void Talent_Is_Modeled_And_Takes_Effect(int talentId, string evidence)
    {
        foreach (var targets in new[] { 1, 8 })
        {
            var (without, _, gainedWithout) = Run(BaseTalents, targets);
            var (result, hero, gained) = Run([.. BaseTalents, talentId], targets);
            Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
            Assert.True(result.MeanDps > 0);
            var parts = evidence.Split(':', 2);
            var baseline = parts[0] == "aura" ? gainedWithout.GetValueOrDefault(parts[1]) : without.AbilityDpsBreakdown.GetValueOrDefault(parts[1]);
            var amount = parts[0] == "aura" ? gained.GetValueOrDefault(parts[1]) : result.AbilityDpsBreakdown.GetValueOrDefault(parts[1]);
            output.WriteLine($"Talent {talentId} on {targets} target(s): {result.MeanDps:N0} DPS, {evidence} -> {amount:N0} (without: {baseline:N0})");
            Assert.True(amount > baseline, $"Talent {talentId}: no more {evidence} on {targets} target(s)");
        }
    }

    [Theory]
    [InlineData(TheBestDefense.TalentId, "aura:The Best Defense")]
    [InlineData(PunishingStrikes.TalentId, "aura:Punishing Strikes")]
    [InlineData(SecondWind.TalentId, "aura:Second Wind")]
    [InlineData(UnscarredSoul.TalentId, "damage:Unscarred Soul")]
    public void A_Defensive_Proc_Talent_Fires_In_A_Replay_Alone(int talentId, string evidence)
    {
        var (result, hero, gained) = Run([.. BaseTalents, talentId], 3);
        Assert.Single(hero.DefensiveProcs);
        var parts = evidence.Split(':', 2);
        Assert.Equal(0.0, parts[0] == "aura" ? gained.GetValueOrDefault(parts[1]) : result.AbilityDpsBreakdown.GetValueOrDefault(parts[1]));
    }

    [Theory]
    [InlineData(TheBestDefense.TalentId)]
    [InlineData(PunishingStrikes.TalentId)]
    [InlineData(SecondWind.TalentId)]
    [InlineData(UnscarredSoul.TalentId)]
    public void A_Replay_Fires_A_Defensive_Proc_Talent_At_Its_Proof(int talentId)
    {
        var character = Character();
        character.Talents = [.. BaseTalents, talentId];
        var enemy = new UnitRef(100, 1);
        var proof = talentId switch
        {
            TheBestDefense.TalentId => TheBestDefense.Buff.LogId,
            PunishingStrikes.TalentId => PunishingStrikes.Buff.LogId,
            SecondWind.TalentId => SecondWind.Buff.LogId,
            _ => LogIds.Effect(UnscarredSoul.ReflectEffectId),
        };
        var script = new ReplayScript
        {
            Schema = ReplayScript.SchemaVersion,
            ReportCode = "test",
            FightId = 1,
            FightName = "Test",
            DurationSeconds = 10,
            Player = new ReplayPlayer { Id = 1, Name = "Tester", Hero = "Helena" },
            Character = character,
            Commands = [new ReplayCommand { Time = 0.5, Kind = CommandKind.EnemyArise, Enemy = enemy, Name = "Dummy", MaxHp = 1e9, Hp = 1e9 }],
            Observations = new ReplayObservations
            {
                Auras = talentId == UnscarredSoul.TalentId ? [] :
                [
                    new LogAura { Time = 5.0, Type = LogAuraType.ApplyBuff, AbilityId = proof, Source = new UnitRef(1, 1), Target = new UnitRef(1, 1),
                        Stack = talentId == PunishingStrikes.TalentId ? 2 : null },
                ],
                Damage = talentId == UnscarredSoul.TalentId
                    ? [new LogDamage { Time = 5.0, AbilityId = proof, AbilityName = UnscarredSoul.TalentName, Target = enemy, Amount = 1000 }]
                    : [],
            },
        };
        var hero = ReplayDriver.CreateHero(script);
        var gains = new List<AuraGain>();
        hero.Auras.OnGained += (aura, _, now) => gains.Add(new(aura.Def.Name, aura.Stacks));
        var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        switch (talentId)
        {
            case TheBestDefense.TalentId:
                Assert.Contains(gains, g => g.Name == TheBestDefense.TalentName);
                break;
            case PunishingStrikes.TalentId:
                Assert.Contains(gains, g => g.Name == PunishingStrikes.TalentName && g.Stacks == 2);
                break;
            case SecondWind.TalentId:
                Assert.Contains(gains, g => g.Name == SecondWind.TalentName);
                break;
            default:
                Assert.Contains(result.AllHits, h => h.AbilityId == proof && h.Log != null);
                break;
        }
    }

    [Fact]
    public void Lingering_Rush_Lengthens_Blood_Rally()
    {
        var without = Import(BaseTalents).GetAbility<SweepingStrike>()!;
        var with = Import([.. BaseTalents, LingeringRush.TalentId]).GetAbility<SweepingStrike>()!;
        Assert.Equal(6.0, without.BloodRallyBuff.Duration.TotalSeconds);
        Assert.Equal(0.05, without.BloodRallyHealShare);
        Assert.Equal(12.0, with.BloodRallyBuff.Duration.TotalSeconds);
        Assert.Equal(0.04, with.BloodRallyHealShare);
    }

    [Fact]
    public void Sharpened_Blade_Raises_Power_Strike_Damage()
    {
        var (without, _, _) = Run(BaseTalents, 1);
        var (with, _, _) = Run([.. BaseTalents, SharpenedBlade.TalentId], 1);
        var before = without.AbilityDpsBreakdown.GetValueOrDefault(PowerStrike.AbilityName);
        var after = with.AbilityDpsBreakdown.GetValueOrDefault(PowerStrike.AbilityName);
        output.WriteLine($"Sharpened Blade: Power Strike {before:N0} -> {after:N0} DPS");
        Assert.True(after > before, $"Power Strike {before:N0} -> {after:N0} DPS");
    }

    [Theory]
    [InlineData(RazorCrash.ChestItemId, "damage:Razor Shrapnel")]
    [InlineData(IronSentinel.HeadItemId, "aura:Empowered Shield Slam")]
    [InlineData(VanguardsAdvance.LegsItemId, "damage:Shockwave")]
    public void Legendary_Is_Modeled_And_Takes_Effect(int itemId, string evidence)
    {
        var (without, _, gainedWithout) = Run(BaseTalents, 3, legendaryItemIds: []);
        var (with, hero, gained) = Run(BaseTalents, 3, legendaryItemIds: [itemId]);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Legendary"));
        Assert.Single(hero.Legendaries);
        var parts = evidence.Split(':', 2);
        var baseline = parts[0] == "aura" ? gainedWithout.GetValueOrDefault(parts[1]) : without.AbilityDpsBreakdown.GetValueOrDefault(parts[1]);
        var amount = parts[0] == "aura" ? gained.GetValueOrDefault(parts[1]) : with.AbilityDpsBreakdown.GetValueOrDefault(parts[1]);
        output.WriteLine($"Legendary item {itemId}: {with.MeanDps:N0} DPS, {evidence} -> {amount:N0} (without: {baseline:N0})");
        Assert.True(amount > baseline, $"Legendary item {itemId}: no more {evidence}");
    }

    [Fact]
    public void Every_Talent_In_Helenas_Tree_Is_Modeled()
    {
        Assert.Equal(18, Helena.TalentTree.Length);
        foreach (var slot in Helena.TalentTree) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, hero, _) = Run(Helena.TalentTree.Select(s => s.TalentId), 1, iterations: 1);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
    }

    private static CharacterBuild Character() => System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "helena_character.json")))!;

    private static Hero Import(IEnumerable<int> talentIds, int[]? legendaryItemIds = null)
    {
        var build = Character();
        build.Talents = talentIds.ToList();
        if (legendaryItemIds != null) build.LegendaryItemIds = [.. legendaryItemIds];
        return HeroImporter.Import(build);
    }

    private readonly record struct AuraGain(string Name, int Stacks);

    private readonly record struct TalentRun(MonteCarloResult Result, Hero Hero, Dictionary<string, int> Gained);

    private static TalentRun Run(IEnumerable<int> talentIds, int targets, int iterations = 10,
        int[]? legendaryItemIds = null)
    {
        var hero = Import(talentIds, legendaryItemIds);
        var gained = new Dictionary<string, int>();
        hero.Auras.OnGained += (aura, _, _) => gained[aura.Def.Name] = gained.GetValueOrDefault(aura.Def.Name) + 1;
        var result = new MonteCarloSimulator(() => hero, AplParser.ParseScript(Apl))
            .Run(SimTime.FromSeconds(300), iterations, targets, degreeOfParallelism: 1);
        return new(result, hero, gained);
    }
}
