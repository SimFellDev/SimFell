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
        var settings = new SimSettings(10, 20);
        AssertRoundTrip(new RankRequest(profile, settings, [new(3, change), new(4, new BuildChange())], RankOptions.For(Role.Dps, incomingDamage: true)));

        var result = await new LocalSimEngine().SimulateAsync(profile with { ActionList = "actions+=/frost_bolt\n" }, settings);
        AssertRoundTrip(new RankResult(new(null, 10, 1, 100, 3), [new(3, 11, 1, 100, 1)], [new(2, 1, true, 300)], [new(null, result), new(3, result)]));
        AssertRoundTrip(new RankProgress(1, 3, 100, 5_000_000_000));
    }

    [Theory]
    [InlineData(Role.Dps, true, RankMeasure.Dps)]
    [InlineData(Role.Tank, true, RankMeasure.Ehrps)]
    [InlineData(Role.Tank, false, RankMeasure.Dps)]
    [InlineData(Role.Healer, true, RankMeasure.Hps)]
    [InlineData(Role.Healer, false, RankMeasure.Hps)]
    public void A_Role_Has_Its_Measure(Role role, bool incomingDamage, RankMeasure measure) =>
        Assert.Equal(measure, RankOptions.For(role, incomingDamage).Measure);

    private static void AssertRoundTrip<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, SimChunks.Json);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<T>(json, SimChunks.Json), SimChunks.Json));
    }
}
