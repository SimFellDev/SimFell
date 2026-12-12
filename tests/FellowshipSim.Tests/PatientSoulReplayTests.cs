using System.Text;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class PatientSoulReplayTests
{
    private readonly record struct RoundedHealthReading(double Time, double EngineMax);

    private const string Fight = """
        { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
          "fight": { "id": 9, "name": "Wraithtide Vault", "startTime": 100000, "endTime": 110000, "friendlyPlayers": [1, 2] },
          "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Sylvie" },
            { "id": 2, "name": "Shield", "type": "Player", "subType": "Helena" }, { "id": 27, "name": "Brute", "type": "NPC" } ],
            "abilities": [ { "gameID": 995, "name": "Rune of Renewal", "type": "8" }, { "gameID": 1002150, "name": "Patient Soul", "type": "1" } ] },
          "events": [
            { "timestamp": 100000, "type": "combatantinfo", "sourceID": 1, "armor": 539, "health": 21000, "stamina": 0, "gear": [] },
            { "timestamp": 100000, "type": "combatantinfo", "sourceID": 2, "armor": 1000, "health": 30000, "stamina": 500, "gear": [] },
            { "timestamp": 100500, "type": "heal", "sourceID": 2, "targetID": 1, "abilityGameID": 995, "hitType": 1, "amount": 0, "overheal": 100,
              "targetResources": { "hitPoints": 21000, "maxHitPoints": 21000 } },
            { "timestamp": 101000, "type": "removebuff", "sourceID": 1, "targetID": 1, "abilityGameID": 1002150,
              "targetResources": { "hitPoints": 20000, "maxHitPoints": 20000 } },
            { "timestamp": 102000, "type": "heal", "sourceID": 2, "targetID": 1, "abilityGameID": 995, "hitType": 1, "amount": 0, "overheal": 100,
              "targetResources": { "hitPoints": 20000, "maxHitPoints": 20000 } }
          ] }
        """;

    [Fact]
    public void Both_Effects_Raise_Max_Health_By_The_Game_Datas_Multiplier()
    {
        Assert.Equal(2149, PatientSoul.BuffEffectId);
        Assert.Equal(2150, PatientSoul.PersistingBuffEffectId);
        Assert.Equal(1.05, PatientSoul.MaxHealthMultiplier);
        var hero = FellowshipSim.Core.Catalog.CreateHero("Sylvie");
        new PatientSoul().Bind(hero);
        var standing = Assert.Single(hero.SituationalAuras);
        var persisting = Assert.Single(hero.LoggedSituationalAuras);
        Assert.Equal(1002149, standing.LogId);
        Assert.Equal(1002150, persisting.LogId);
        foreach (var aura in new[] { standing, persisting })
            Assert.Contains(aura.Modifiers, m => m.Type == StatType.MaxHealth && m.Operation == ModifierOp.MultiplyCompound && m.Value == 1.05);
    }

    [Fact]
    public void The_Logged_Max_Health_Has_The_Auras_Up_At_The_Start_In_It()
    {
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(Fight), 1));
        script.Character!.Augmentations.Add(new BuildEntry(PatientSoul.SigilId, 1));
        var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        Assert.Equal([new RoundedHealthReading(0.5, 21000.0), new RoundedHealthReading(2.0, 20000.0)], result.HealthReadings.Select(r => new RoundedHealthReading(r.Time, Math.Round(r.EngineMax, 6))));
        Assert.DoesNotContain(result.HealthReadings, r => r.Corrected);
    }
}
