using System.Text;
using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// The replay of damage taken and healing on a hand-made fight: a Sylvie player (1, Armor 539, health 20,000) and a Helena
/// player (2), hit by enemy 27. Abilities 999900 and 999901 are of no creature, so the log's rule gives their terms: 999900 is of FellowshipLogs type 1 (Physical) and has a dodge, so it is the auto
/// attack preset; ability 999901 is of type 1024 (Magic).
/// </summary>
public class HealthReplayTests
{
    private const string Fight = """
        { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
          "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100000, "endTime": 200000, "friendlyPlayers": [1, 2] },
          "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Sylvie" },
            { "id": 2, "name": "Shield", "type": "Player", "subType": "Helena" }, { "id": 27, "name": "Brute", "type": "NPC" } ],
            "abilities": [ { "gameID": 999900, "name": "Attack", "type": "1" }, { "gameID": 999901, "name": "Bolt", "type": "1024" },
              { "gameID": 1001321, "name": "Luminous Barrier", "type": "1" }, { "gameID": 995, "name": "Rune of Renewal", "type": "8" },
              { "gameID": 1001932, "name": "Unyielding Vitality", "type": "1" }, { "gameID": 1001969, "name": "Sentinel's Bastion - II", "type": "1" } ] },
          "events": [
            { "timestamp": 100000, "type": "combatantinfo", "sourceID": 1, "armor": 539, "health": 20000, "stamina": 0, "gear": [] },
            { "timestamp": 100000, "type": "combatantinfo", "sourceID": 2, "armor": 1000, "health": 30000, "stamina": 500, "gear": [] },
            { "timestamp": 101000, "type": "damage", "sourceID": 27, "sourceInstance": 1, "targetID": 1, "abilityGameID": 999900, "hitType": 1,
              "unmitigatedAmount": 1000, "amount": 708, "mitigated": 292, "targetResources": { "hitPoints": 19292, "maxHitPoints": 20000 } },
            { "timestamp": 102000, "type": "damage", "sourceID": 27, "sourceInstance": 1, "targetID": 1, "abilityGameID": 999900, "hitType": 7, "amount": 0 },
            { "timestamp": 103000, "type": "applybuff", "sourceID": 2, "targetID": 1, "abilityGameID": 1001321, "absorb": 500, "duration": 30000 },
            { "timestamp": 104000, "type": "damage", "sourceID": 27, "sourceInstance": 1, "targetID": 1, "abilityGameID": 999901, "hitType": 1,
              "unmitigatedAmount": 800, "amount": 500, "absorbed": 300, "targetResources": { "hitPoints": 18792, "maxHitPoints": 20000 } },
            { "timestamp": 104000, "type": "absorbed", "sourceID": 2, "targetID": 1, "abilityGameID": 1001321, "attackerID": 27, "attackerInstance": 1,
              "amount": 300, "extraAbilityGameID": 999901 },
            { "timestamp": 105000, "type": "heal", "sourceID": 2, "targetID": 1, "abilityGameID": 995, "hitType": 1, "amount": 1000, "overheal": 0,
              "targetResources": { "hitPoints": 19792, "maxHitPoints": 20000 } },
            { "timestamp": 106000, "type": "damage", "sourceID": 27, "sourceInstance": 1, "targetID": 1, "abilityGameID": 999900, "hitType": 2,
              "unmitigatedAmount": 1200, "amount": 849, "mitigated": 351, "targetResources": { "hitPoints": 10000, "maxHitPoints": 20000 } },
            { "timestamp": 107000, "type": "cast", "sourceID": 2, "targetID": 27, "abilityGameID": 7,
              "sourceResources": { "hitPoints": 15000, "maxHitPoints": 30000 } },
            { "timestamp": 108000, "type": "death", "sourceID": 27, "targetID": 2, "abilityGameID": 999900 },
            { "timestamp": 109000, "type": "cast", "sourceID": 2, "targetID": 27, "abilityGameID": 7,
              "sourceResources": { "hitPoints": 30000, "maxHitPoints": 30000 } },
            { "timestamp": 109500, "type": "damage", "sourceID": 27, "sourceInstance": 1, "targetID": 1, "abilityGameID": 999901, "hitType": 1,
              "unmitigatedAmount": 100000, "amount": 18000, "overkill": 82000 },
            { "timestamp": 110000, "type": "heal", "sourceID": 1, "targetID": 1, "abilityGameID": 1001932, "hitType": 1, "amount": 400, "overheal": 200 },
            { "timestamp": 111000, "type": "applybuff", "sourceID": 1, "targetID": 1, "abilityGameID": 1001969, "absorb": 1000, "duration": 60000 },
            { "timestamp": 112000, "type": "damage", "sourceID": 27, "sourceInstance": 1, "targetID": 1, "abilityGameID": 999901, "hitType": 1,
              "unmitigatedAmount": 400, "amount": 0, "absorbed": 400 },
            { "timestamp": 112000, "type": "absorbed", "sourceID": 1, "targetID": 1, "abilityGameID": 1001969, "attackerID": 27, "attackerInstance": 1,
              "amount": 400, "extraAbilityGameID": 999901 }
          ] }
        """;

    private static ReplayScript Script() => ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(Fight), 1));

    /// <summary>
    /// The replay of <see cref="Fight"/> with a heal of the engine's own beside it: 500 of no ability
    /// at 10 s. Sentinel's Bastion - II (1001969) is a gem absorb the replay takes from the log.
    /// </summary>
    private static (ReplayResult Result, ReplayDriver Driver) Replay(ReplayOptions? options = null)
    {
        var script = Script();
        var hero = ReplayDriver.CreateHero(script);
        var driver = new ReplayDriver(hero, script, options ?? new ReplayOptions { StopOnFirstFailure = false });
        driver.Context.ScheduleAt(SimTime.FromSeconds(10), c => c.ApplyHeal(hero, null, c.HeroMember, 500, false, 0.0, 1.0, 0.2));
        return (driver.Run(), driver);
    }

    [Fact]
    public void The_Script_Has_Each_Hit_Heal_Absorb_And_Members_Health()
    {
        using var doc = JsonDocument.Parse(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(Fight), 1));
        var observations = doc.RootElement.GetProperty("observations");
        var hits = observations.GetProperty("hits_taken").EnumerateArray().ToList();
        Assert.Equal(6, hits.Count);
        Assert.Equal(1.0, hits[0].GetProperty("t").GetDouble());
        Assert.Equal(1000, hits[0].GetProperty("unmitigated").GetDouble());
        Assert.Equal(1, hits[0].GetProperty("ability_type").GetInt32());
        Assert.Equal(19292, hits[0].GetProperty("hp").GetDouble());
        Assert.Equal(1024, hits[2].GetProperty("ability_type").GetInt32());
        Assert.Equal(300, hits[2].GetProperty("absorbed").GetDouble());
        Assert.Equal(82000, hits[4].GetProperty("overkill").GetDouble());
        Assert.Equal(JsonValueKind.Null, hits[1].GetProperty("hp").ValueKind);

        var heals = observations.GetProperty("heals").EnumerateArray().ToList();
        Assert.Equal([(2, 995, 1000.0), (1, 1001932, 400.0)], heals.Select(h => (h.GetProperty("source").GetInt32(), h.GetProperty("ability_id").GetInt32(), h.GetProperty("amount").GetDouble())));
        Assert.Equal(200, heals[1].GetProperty("overheal").GetDouble());

        var absorbs = observations.GetProperty("absorbs").EnumerateArray().ToList();
        Assert.Equal([(2, 1001321, 500.0), (1, 1001969, 1000.0)], absorbs.Select(a => (a.GetProperty("source").GetInt32(), a.GetProperty("ability_id").GetInt32(), a.GetProperty("absorb").GetDouble())));
        var absorbed = observations.GetProperty("absorbed").EnumerateArray().ToList();
        Assert.Equal([(1001321, 300.0, 999901), (1001969, 400.0, 999901)], absorbed.Select(a => (a.GetProperty("ability_id").GetInt32(), a.GetProperty("amount").GetDouble(), a.GetProperty("hit_ability_id").GetInt32())));

        var members = doc.RootElement.GetProperty("commands").EnumerateArray()
            .Where(c => c.GetProperty("kind").GetString()!.StartsWith("member_"))
            .Select(c => (c.GetProperty("t").GetDouble(), c.GetProperty("kind").GetString(), c.GetProperty("member").GetInt32())).ToList();
        Assert.Equal([(7.0, "member_health", 2), (8.0, "member_death", 2), (9.0, "member_revive", 2), (9.0, "member_health", 2)], members);

        var player = doc.RootElement.GetProperty("players").GetProperty("2");
        Assert.Equal("Helena", player.GetProperty("hero").GetString());
        Assert.Equal(500, player.GetProperty("stamina").GetDouble());
        Assert.Equal(1000, player.GetProperty("armor").GetDouble());
    }

    [Fact]
    public void A_Hit_Taken_Has_The_Engines_Mitigated_And_Absorbed()
    {
        var (result, _) = Replay();
        Assert.Equal(6, result.HitsTaken.Count);
        // Armor 539: 1 - 0.00052 x 539 / (0.7 + 0.00048 x 539) = 0.707652 of the hit.
        var first = result.HitsTaken[0];
        Assert.Equal(EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags, first.Flags);
        Assert.Equal(1000, first.Engine.Unmitigated, 6);
        Assert.Equal(292.348, first.Engine.Mitigated, 3);
        Assert.Equal(707.652, first.Engine.Amount, 3);
        Assert.Equal(IncomingHitOutcome.Dodge, result.HitsTaken[1].Engine.Outcome);
        // The Magic hit: no armor, and the other caster's absorb takes the log's 300.
        var bolt = result.HitsTaken[2];
        Assert.Equal(DamageSchool.Magic, bolt.School);
        Assert.Equal(0, bolt.Engine.Mitigated, 6);
        Assert.Equal(300, bolt.Engine.Absorbed, 6);
        Assert.Equal(500, bolt.Engine.Amount, 6);
        // The crit's unmitigated amount is the log's: 1,200 / 1.2 x 1.2.
        var crit = result.HitsTaken[3];
        Assert.Equal(IncomingHitOutcome.Crit, crit.Engine.Outcome);
        Assert.Equal(1200, crit.Engine.Unmitigated, 6);
        Assert.Equal(849.182, crit.Engine.Amount, 3);
        // The hero's own absorb takes the hit of 400.
        Assert.Equal(400, result.HitsTaken[5].Engine.Absorbed, 6);
        Assert.Equal(0, result.HitsTaken[5].Engine.Amount, 6);
    }

    [Fact]
    public void A_Hit_Over_The_Heros_Health_Stops_It_At_1()
    {
        var (_, driver) = Replay();
        // The hit of 100,000 at 9.5 s leaves 1, the heal of 500 at 10 s gives 501, and the log's Unyielding Vitality at 11 s
        // (a gem heal the replay takes from the log) restores its 400 + 200.
        var health = driver.Context.HeroMember.Health;
        Assert.False(health.IsDead);
        Assert.Equal(1101, health.Current, 6);
    }

    /// <summary>
    /// A Sylvie player with Ruby at 1,000 (Unyielding Vitality - II) dies at 2 s and is resurrected at 4 s. The log has one heal
    /// of Unyielding Vitality - II (1001933) after it, at 6 s: 300 and 0 overheal.
    /// </summary>
    private const string ReviveFight = """
        { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
          "fight": { "id": 7, "name": "Wraithtide Vault", "startTime": 100000, "endTime": 120000, "friendlyPlayers": [1] },
          "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Sylvie" }, { "id": 27, "name": "Brute", "type": "NPC" } ],
            "abilities": [ { "gameID": 1001933, "name": "Unyielding Vitality", "type": "1" } ] },
          "events": [
            { "timestamp": 100000, "type": "combatantinfo", "sourceID": 1, "armor": 539, "health": 20000, "stamina": 0, "gear": [] },
            { "timestamp": 102000, "type": "death", "sourceID": 27, "targetID": 1, "abilityGameID": 999900 },
            { "timestamp": 104000, "type": "resurrect", "sourceID": 1, "targetID": 1, "abilityGameID": 1 },
            { "timestamp": 106000, "type": "heal", "sourceID": 1, "targetID": 1, "abilityGameID": 1001933, "hitType": 1, "amount": 300, "overheal": 0 }
          ] }
        """;

    [Fact]
    public void After_A_Revive_The_Gem_Heals_Are_The_Logs_Alone()
    {
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(ReviveFight), 1));
        script.Character!.GemPower[FellowshipSim.Core.Customization.Gems.GemColor.Ruby] = 1000;
        var driver = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false });
        var result = driver.Run();

        // The revive's health and the log's 300; Unyielding Vitality's own heals every 2 s stay off.
        var health = driver.Context.HeroMember.Health;
        Assert.False(health.IsDead);
        Assert.Equal(Math.Max(1.0, Core.Customization.CommonAbilities.Revive.HealthShare * health.Max) + 300, health.Current, 6);
        var heal = Assert.Single(result.Heals);
        Assert.Equal((1001933, 300.0), (heal.Id, heal.Engine.Raw));
    }

    [Fact]
    public void Another_Casters_Heal_And_Absorb_Are_The_Logs()
    {
        var (result, _) = Replay();
        // Before the heal at 5 s: 20,000 - 707.652 - 500; the heal restores 1,000, and the log's 19,792 is within 5%.
        var readings = result.HealthReadings;
        Assert.Equal([1.0, 4.0, 5.0, 6.0], readings.Select(r => r.Time));
        Assert.Equal(19792.348, readings[2].EngineHp, 3);
        Assert.False(readings[2].Corrected);
        var external = result.AbsorbApplications.Single(a => !a.ByHero);
        Assert.Equal((1001321, 500.0), (external.Id, external.Amount));
        Assert.Equal(300, result.ExternalAbsorbed[1001321], 6);
    }

    [Fact]
    public void A_Health_Further_Than_5_Percent_From_The_Logs_Is_Corrected()
    {
        var (result, driver) = Replay();
        // At 6 s the engine has 19,792.348 - 849.182 = 18,943.166 and the log 10,000: more than 1,000 apart.
        var reading = result.HealthReadings[3];
        Assert.Equal(18943.166, reading.EngineHp, 3);
        Assert.True(reading.Corrected);
        Assert.Equal(1, result.HealthReadings.Count(r => r.Corrected));
        // The member's health is the log's, and its death and return the log's.
        var member = driver.Context.Party[1];
        Assert.False(member.Health.IsDead);
        Assert.Equal(Math.Min(30000, member.Health.Max), member.Health.Current, 6);
    }

    /// <summary>
    /// With an absorb pool left after the hit the absorbs took the whole hit: H is 0 and the log's amount, absorbed − pool
    /// left, is no health. With none left, H is amount − the absorbs' parts, and a hook's part (Stagger) is outside it.
    /// </summary>
    [Fact]
    public void A_Logged_Hits_Health_Lost_Reads_The_Absorb_Pool_Left()
    {
        var withPool = new HitTakenPair(new LogHitTaken { Unmitigated = 1000, Amount = 100, Absorbed = 600, AbsorbLeft = 500 }, default,
            DamageSchool.Magic, EffectCalculationFlags.None, default);
        Assert.Equal((0.0, 600.0), (withPool.LogHealthLoss, withPool.LogAfterMitigation));
        var emptied = new HitTakenPair(new LogHitTaken { Unmitigated = 1000, Amount = 700, Absorbed = 400, AbsorbLeft = 0 }, default,
            DamageSchool.Magic, EffectCalculationFlags.None, default);
        Assert.Equal((300.0, 700.0), (emptied.LogHealthLoss, emptied.LogAfterMitigation));
        // Absorbs' 300 and Stagger's 90 (a hook's part, outside the amount): H = 510 − 300 = 210, and T = 300 + 90 + 210.
        var staggered = new HitTakenPair(new LogHitTaken { Unmitigated = 1000, Amount = 510, Absorbed = 390, AbsorbLeft = 0 }, default,
            DamageSchool.Magic, EffectCalculationFlags.None, default, HookParts: 90);
        Assert.Equal((210.0, 600.0), (staggered.LogHealthLoss, staggered.LogAfterMitigation));
    }

    [Fact]
    public void The_Sections_Have_The_Replays_Numbers()
    {
        var (result, _) = Replay();
        var t = HealthMeasure.From(result);

        var attack = t.Taken.Single(r => r.Id == 999900);
        Assert.Equal((3, 3, 0, 3), (attack.Hits, attack.Compared, attack.SumBroken, attack.WithinTwoPercent));
        Assert.Equal(643, attack.LogMitigated);
        Assert.Equal(643.166, attack.EngineMitigated, 3);
        Assert.Equal(1557, attack.LogAmount);
        Assert.Equal(1556.834, attack.EngineAmount, 3);
        var bolt = t.Taken.Single(r => r.Id == 999901);
        // The killing hit's log amount has its overkill: 18,000 + 82,000.
        Assert.Equal((3, 3, 0), (bolt.Hits, bolt.Compared, bolt.SumBroken));
        Assert.Equal(700, bolt.LogAbsorbed);
        Assert.Equal(700, bolt.EngineAbsorbed, 6);
        // After mitigation, the log's T = absorbed + H with no pool left: 300 + 200, 100,000 and 400 + 0; the engine's is the
        // magic hits' unmitigated 800, 100,000 and 400.
        Assert.Equal(100900, bolt.LogAmount);
        Assert.Equal(101200, bolt.EngineAmount, 6);
        // Health lost, H = max(amount + overkill − absorbed, 0): 200, 100,000 and 0; the engine's 500, 100,000 and 0.
        Assert.Equal(100200, bolt.LogHealthLoss);
        Assert.Equal(100500, bolt.EngineHealthLoss, 6);

        var outcomes = t.Outcomes.ToDictionary(o => o.Outcome);
        Assert.Equal(6, outcomes["Hits"].LogCount);
        Assert.Equal(1, outcomes["Dodges"].LogCount);
        Assert.Equal(1, outcomes["Crits"].LogCount);
        // Three auto attacks, each with the miss chance 0.05 first.
        Assert.Equal(0.15, outcomes["Misses"].ExactExpected, 9);

        // The engine's heal of no ability has no log heal; Unyielding Vitality is the log's own heal.
        var mine = Assert.Single(t.Healing, h => h.Id == 0);
        Assert.Equal((0, 1, 0), (mine.LogHeals, mine.EngineHeals, mine.Paired));
        var heal = Assert.Single(t.Healing, h => h.Id == 1001932);
        Assert.Equal((1, 1, 1, 1), (heal.LogHeals, heal.EngineHeals, heal.Paired, heal.WithinSpread));
        Assert.Equal(600, heal.LogRaw);
        Assert.Equal(600, heal.EngineRaw, 6);
        Assert.Equal(1.0, heal.Calibration, 9);

        var own = t.Absorbs.Single(r => r.ByHero);
        Assert.Equal((1001969, 1, 1, 1000.0, 1000.0, 400.0), (own.Id, own.LogApplications, own.EngineApplications, own.LogApplied, own.EngineApplied, own.LogAbsorbed));
        Assert.Equal(400, own.EngineAbsorbed, 6);
        var other = t.Absorbs.Single(r => !r.ByHero);
        Assert.Equal((1001321, 1, 1, 500.0, 500.0, 300.0), (other.Id, other.LogApplications, other.EngineApplications, other.LogApplied, other.EngineApplied, other.LogAbsorbed));
        Assert.Equal(300, other.EngineAbsorbed, 6);

        Assert.Equal((4, 1, 6), (t.Health.Readings, t.Health.Corrections, t.Health.HitsTaken));
        Assert.False(t.HealthOnTarget());

        var text = new StringBuilder();
        HeroAccuracyTests.FormatHealth(text, HealthMeasure.Merge([t, t]));
        string formatted = text.ToString();
        Assert.Contains("damage taken:", formatted);
        // The share has the current culture's percent format, as the measure's text has.
        Assert.Contains($"readings 8, corrections 2 ({2 / 12.0:P1} of 12 hits taken, off target)", formatted);
    }

    /// <summary>
    /// A hit of an effect on the Sylvie player (1, health 20,000): log ID 1999902, effect 999902's ID + 1,000,000, Magic. The
    /// Helena player's (2) Luminous Barrier of 1,500 takes 1,500 of it, and its <c>absorbed</c> event names the hit by the
    /// effect's game ID, 999902. No pool is left, so the log's <c>amount</c> is H + A: 2,500 + 1,500, and
    /// <c>hitPoints</c> is 20,000 − 4,000.
    /// </summary>
    private const string EffectHitFight = """
        { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
          "fight": { "id": 8, "name": "Wraithtide Vault", "startTime": 100000, "endTime": 110000, "friendlyPlayers": [1, 2] },
          "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Sylvie" },
            { "id": 2, "name": "Shield", "type": "Player", "subType": "Helena" }, { "id": 27, "name": "Brute", "type": "NPC" } ],
            "abilities": [ { "gameID": 1999902, "name": "Bolt Effect", "type": "1024" }, { "gameID": 1001321, "name": "Luminous Barrier", "type": "1" } ] },
          "events": [
            { "timestamp": 100000, "type": "combatantinfo", "sourceID": 1, "armor": 539, "health": 20000, "stamina": 0, "gear": [] },
            { "timestamp": 100000, "type": "combatantinfo", "sourceID": 2, "armor": 1000, "health": 30000, "stamina": 500, "gear": [] },
            { "timestamp": 100500, "type": "applybuff", "sourceID": 2, "targetID": 1, "abilityGameID": 1001321, "absorb": 1500, "duration": 30000 },
            { "timestamp": 101000, "type": "damage", "sourceID": 27, "sourceInstance": 1, "targetID": 1, "abilityGameID": 1999902, "hitType": 1,
              "unmitigatedAmount": 4000, "amount": 4000, "absorbed": 1500,
              "targetResources": { "hitPoints": 16000, "maxHitPoints": 20000, "absorb": 0 } },
            { "timestamp": 101000, "type": "absorbed", "sourceID": 2, "targetID": 1, "abilityGameID": 1001321, "attackerID": 27, "attackerInstance": 1,
              "amount": 1500, "extraAbilityGameID": 999902 }
          ] }
        """;

    private static ReplayResult ReplayEffectHit() =>
        ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(EffectHitFight), 1)) is var script
            ? new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run()
            : null!;

    [Fact]
    public void Another_Casters_Absorb_Takes_Its_Part_Of_A_Hit_Of_An_Effect()
    {
        var result = ReplayEffectHit();
        var hit = Assert.Single(result.HitsTaken);
        Assert.Equal(1999902, hit.Log.AbilityId);
        Assert.Equal(1500, hit.Engine.Absorbed, 6);
        Assert.Equal(2500, hit.Engine.Amount, 6);
        Assert.Equal(1500, result.ExternalAbsorbed[1001321], 6);
    }

    [Fact]
    public void A_Health_Reading_At_A_Hit_Is_The_Logged_Health_With_The_Absorbed_Part_Back()
    {
        // The logged 16,000 + 4,000 − H 2,500: 17,500, the engine's 20,000 − 2,500.
        var reading = Assert.Single(ReplayEffectHit().HealthReadings);
        Assert.Equal(17500, reading.LogHp, 6);
        Assert.Equal(17500, reading.EngineHp, 6);
        Assert.False(reading.Corrected);
        // With a pool left the absorbs took the whole hit: H is 0, and the health is the logged one + amount.
        var pooled = new LogHitTaken { Unmitigated = 1500, Amount = 200, Absorbed = 1200, AbsorbLeft = 300 };
        Assert.Equal(17200, HitTakenPair.HealthAfter(pooled, 17000, 0), 6);
        // A hook's part (Stagger) is outside the amount: H = 510 − 300, and the health is the logged one + 300.
        var staggered = new LogHitTaken { Unmitigated = 1000, Amount = 510, Absorbed = 390, AbsorbLeft = 0 };
        Assert.Equal(17300, HitTakenPair.HealthAfter(staggered, 17000, 90), 6);
    }

    [Fact]
    public void A_Correction_Sets_The_Logs_Health_After_The_Event()
    {
        // At 2 s a heal of 4,000 from the Helena player, with the log's health after it 12,000: the engine's 17,500 before
        // the heal is nearer than its 20,000 after, 5,500 apart, so the reading is corrected and the health is the log's 12,000.
        string fight = EffectHitFight.Replace("\"extraAbilityGameID\": 999902 }",
            """
            "extraAbilityGameID": 999902 }, { "timestamp": 102000, "type": "heal", "sourceID": 2, "targetID": 1, "abilityGameID": 995,
              "hitType": 1, "amount": 4000, "overheal": 0, "targetResources": { "hitPoints": 12000, "maxHitPoints": 20000 } }
            """);
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(fight), 1));
        var driver = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false });
        var result = driver.Run();
        var reading = result.HealthReadings[1];
        Assert.Equal((2.0, 17500.0, true), (reading.Time, reading.EngineHp, reading.Corrected));
        Assert.Equal(12000, driver.Context.HeroMember.Health.Current, 6);
    }

    [Fact]
    public void A_Defensive_Proc_With_A_Sim_Trigger_Fires_From_Its_Engine_Event_Alone()
    {
        // Helena's Second Wind buff (effect 1215) gained at 2 s is the proof of the proc "second_wind".
        string fight = Fight.Replace("""{ "timestamp": 102000, "type": "damage",""",
            """{ "timestamp": 102000, "type": "applybuff", "sourceID": 1, "targetID": 1, "abilityGameID": 1001215, "duration": 14000 }, { "timestamp": 102000, "type": "damage",""");
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(Encoding.UTF8.GetBytes(fight), 1));
        var hero = ReplayDriver.CreateHero(script);
        int fromLog = 0, fromEngine = 0;
        hero.AddDefensiveProc(Core.Heroes.Helena.Talents.SecondWind.ProcKey, (_, _) => fromLog++);
        hero.AddDefensiveProc(Core.Heroes.Helena.Talents.SecondWind.ProcKey, (_, _) => fromEngine++, simTriggered: true);
        new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        Assert.Equal((1, 0), (fromLog, fromEngine));
    }

    [Fact]
    public void Free_Dice_Deals_The_Logged_Hits_And_Rolls_Their_Outcomes()
    {
        var (result, _) = Replay(new ReplayOptions { FreeDiceSeed = 3, StopOnFirstFailure = false });
        Assert.Empty(result.HitsTaken);
        Assert.Equal(6, result.ExpectedOutcomes.Hits);
        Assert.Equal(0.15, result.ExpectedOutcomes.Misses, 9);
    }
}
