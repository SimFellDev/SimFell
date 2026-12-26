using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class RankingTypesTests
{
    [Fact]
    public async Task A_Ranking_Request_And_Its_Result_Round_Trip_Through_Json()
    {
        var profile = SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", "winter-reset_rime.simc"));
        var change = new BuildChange(profile.Build.Gear, [new(new(ModifierKind.Aspect, 31), -1)], [41], [52]);
        var settings = new SimSettings(10, 20, Seed: 1);
        AssertRoundTrip(new RankRequest(profile, settings, [new(3, change), new(4, new BuildChange())], RankOptions.For(RankingKind.Droptimizer, "Rime", settings, 60)));

        var result = await new LocalSimEngine().SimulateAsync(profile with { ActionList = "actions+=/frost_bolt\n" }, settings);
        AssertRoundTrip(new RankResult(new(null, 10, 1, 100, 3), [new(3, 11, 1, 100, 1, Precision: RankPrecision.Medium)], [new(2, 1, true, 300, 0.2, RankPrecision.Medium)], [new(null, result), new(3, result)]));
        AssertRoundTrip(new RankProgress(1, 3, 100, 5_000_000_000));
    }

    [Fact]
    public void A_Rows_Stage_Is_Saved_By_Name() =>
        Assert.Contains("\"precision\":\"Medium\"", JsonSerializer.Serialize(new RankRow(1, 10, 1, 400, 1, Precision: RankPrecision.Medium), JsonSerializerOptions.Web));

    [Fact]
    public void A_Saved_Ranking_Of_The_Previous_Form_Opens_With_Its_Stages_By_Number_And_Error()
    {
        var ranking = JsonSerializer.Deserialize<SavedRanking>(
            """
            {"kind":0,"measure":0,"result":{"base":{"candidateId":null,"mean":1000,"margin":2,"fights":6300,"lastStage":2,"gainMargin":null,"bestMargin":null},
            "rows":[{"candidateId":4,"mean":1020,"margin":2,"fights":6300,"lastStage":2,"gainMargin":0.5,"bestMargin":null}],
            "stages":[{"candidates":1,"survivors":1,"survivorLimitReached":false,"fights":200,"targetError":0.4},{"candidates":1,"survivors":1,"survivorLimitReached":true,"fights":12600}],"results":[]},
            "rows":[{"id":4,"label":"x","detail":"","change":{},"dungeons":[]}],"settings":{"iterations":1000},"leftOutRows":0,"notes":[]}
            """, JsonSerializerOptions.Web)!;
        var view = new RankingView(ranking, new CharacterBuild { Hero = "Rime" }, CultureInfo.InvariantCulture);
        Assert.Equal(["Stage 1, to 0.4%: 1 candidate, 200 fights.", "Stage 2: 1 candidate, 12,600 fights, the best 1 kept."], view.StageTexts);
        Assert.Equal("+2.00%", view.GainText(Assert.Single(view.Lines).Result));
        Assert.Null(view.Lines[0].Result.Precision);

        RankStageReport medium = new(48, 20, false, 14_200, 0.2, RankPrecision.Medium);
        view = new RankingView(ranking with { Result = ranking.Result with { Stages = [medium] } }, view.Worn, CultureInfo.InvariantCulture);
        Assert.Equal(["Stage 2, Medium precision (±0.2%): 48 candidates, 14,200 fights."], view.StageTexts);
    }

    [Theory]
    [InlineData(Role.Dps, true, null, "DPS")]
    [InlineData(Role.Tank, true, RankMeasure.Ehrps, "DPS, Self-sustain, Balance")]
    [InlineData(Role.Tank, false, null, "DPS")]
    [InlineData(Role.Healer, true, RankMeasure.Hps, "DPS, Healing, Balance")]
    [InlineData(Role.Healer, false, null, "DPS")]
    public void A_Role_Has_Its_Focuses_And_Balance_Is_The_Default_Of_A_Tank_And_A_Healer(Role role, bool incomingDamage, RankMeasure? survival, string names)
    {
        var focuses = RankFocus.AllOf(role, incomingDamage);
        Assert.Equal(names, string.Join(", ", focuses.Select(f => f.Name)));
        Assert.All(focuses, f => Assert.Equal(survival, f.Survival));
        Assert.Equal(new RankFocus(survival == null ? RankMeasure.Dps : RankMeasure.Balance, survival), RankFocus.DefaultOf(role, incomingDamage));
    }

    private static void AssertRoundTrip<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, SimChunks.Json);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<T>(json, SimChunks.Json), SimChunks.Json));
    }
}
