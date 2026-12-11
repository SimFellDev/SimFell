using System.Text;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class ReflectedHitTests
{
    private const string NoFields = "\"amount\": 0";
    private const string SwingOnTheEnemy = """{ "timestamp": 101000, "type": "damage", "sourceID": 1, "targetID": 27, "abilityGameID": 1061, "hitType": 1, "amount": 1000 },""";

    private static ReplayScript Script(string selfHitFields, string dealt = SwingOnTheEnemy, int ability = 1061) =>
        ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes($$"""
            { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
              "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100000, "endTime": 200000, "friendlyPlayers": [1] },
              "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Sylvie" },
                { "id": 27, "name": "Barbarous Lasher", "type": "NPC" } ],
                "abilities": [ { "gameID": {{ability}}, "name": "Restore Life", "type": "1024" }, { "gameID": 1002240, "name": "Natural Protector", "type": "1" } ] },
              "events": [
                { "timestamp": 100000, "type": "combatantinfo", "sourceID": 1, "armor": 539, "health": 20000, "stamina": 0, "gear": [] },
                {{dealt}}
                { "timestamp": 101000, "type": "absorbed", "sourceID": 1, "targetID": 1, "abilityGameID": 1002240, "attackerID": 1,
                  "amount": 150, "extraAbilityGameID": {{ability}} },
                { "timestamp": 101001, "type": "damage", "sourceID": 1, "targetID": 1, "abilityGameID": {{ability}}, "hitType": 1, {{selfHitFields}},
                  "targetResources": { "hitPoints": 20000, "maxHitPoints": 20000, "absorb": 350 } }
              ] }
            """), 1));

    private static double Paired(ReplayScript script) =>
        HealthReplay.PairAbsorbed(script, new ReplayOptions().AbsorbedPairSeconds).Values.SelectMany(s => s).Sum(a => a.Amount);

    [Fact]
    public void A_Reflected_Hit_Pairs_With_Its_Absorbed_Events() => Assert.Equal(150, Paired(Script(NoFields)));

    [Theory]
    [InlineData("\"amount\": 0, \"absorbed\": 0")]
    [InlineData("\"amount\": 0, \"unmitigatedAmount\": 150")]
    public void A_Hit_With_Its_Absorbed_Or_Unmitigated_Amount_Keeps_Its_Limit(string fields) => Assert.Equal(0, Paired(Script(fields)));

    [Fact]
    public void A_Hit_With_No_Hit_On_An_Enemy_At_Its_Time_Keeps_Its_Limit() => Assert.Equal(0, Paired(Script(NoFields, dealt: "")));

    [Fact]
    public void An_Aura_Of_Solace_Transfer_Keeps_Its_Limit() => Assert.Equal(0, Paired(Script(NoFields, ability: 1002666)));

    [Theory]
    [InlineData(NoFields, 350)]
    [InlineData("\"amount\": 0, \"absorbed\": 0", 500)]
    public void The_Heros_Shield_Loses_The_Reflected_Hit(string fields, double left)
    {
        var script = Script(fields);
        var hero = ReplayDriver.CreateHero(script);
        var driver = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false });
        driver.Context.ScheduleAt(SimTime.FromSeconds(0.5), c => c.ApplyAbsorb(c.HeroMember, hero, 2240, 500, 30, 1.0));
        double at = -1;
        driver.Context.ScheduleAt(SimTime.FromSeconds(2), c => at = c.HeroMember.AbsorbAmount(c.CurrentTime));
        driver.Run();
        Assert.Equal(left, at, 6);
    }
}
