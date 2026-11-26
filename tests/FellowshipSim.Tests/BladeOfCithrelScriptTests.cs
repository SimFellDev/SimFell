using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.CithrelsFall;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Blade of Cithrel's script (<see cref="BladeOfCithrelScript"/>) in a sim of Prvc4XmbdHBaVRKy fight 12's dungeon text with
/// <c>incoming_damage=true</c>, <c>deaths=false</c> and the log's party, the log's tank the hero.
/// </summary>
public class BladeOfCithrelScriptTests(ITestOutputHelper output)
{
    private const string File12 = "Prvc4XmbdHBaVRKy_fight12.raw.json";

    /// <summary>A Blade's completed cast: its slot, its seconds from begin to end, the Blade's health share as it began, and the Blade.</summary>
    private sealed record Cast(int Ability, double Seconds, double HealthShare, EnemyTarget Blade);

    private static string FightPath(string name) => Path.Combine(TestPaths.RepositoryRoot, "data", "fights", name);

    private static List<Cast> Sim(string file)
    {
        byte[] raw = File.ReadAllBytes(FightPath(file));
        using var document = WholeFight.ToDungeonFight(raw);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var party = FightParty.Read(raw).Members;
        var tank = party.First(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank);
        var build = new CharacterBuild { Hero = tank.Hero, PrimaryStat = 200, Stamina = tank.Stamina, Armor = tank.Armor };
        var lines = PartyReader.FromFight(raw, tank.ActorId);
        var hero0 = HeroImporter.Import(build);
        var options = new FightOptions(Dungeon: dungeon)
        {
            IncomingDamage = true,
            Deaths = false,
            Party = [.. lines.Select(l => l.Resolve(hero0.Stats.TotalStamina, hero0.Stats.Armor))],
        };
        var lists = AplParser.ParseScript(DefaultActionLists.Read(tank.Hero, DefaultActionLists.Names(tank.Hero)[0])!);
        var casts = new List<Cast>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.FightBegun += ctx => ctx.EnemySpawned += enemy =>
            {
                if (enemy.Name != BladeOfCithrelGameCreature.NAME) return;
                double began = 0, share = 1;
                enemy.SlotCast += (c, e, slot, _) => { began = c.CurrentTime.TotalSeconds; share = e.HealthFraction; };
                enemy.SlotCastDone += (c, e, slot) =>
                {
                    if (slot.CastTime > 0) lock (casts) casts.Add(new Cast(slot.AbilityId, c.CurrentTime.TotalSeconds - began, share, e));
                };
            };
            return hero;
        }, lists);
        sim.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), 1, degreeOfParallelism: 1, fight: options);
        return casts;
    }

    [Fact]
    public void A_Blade_Casts_With_Enrages_Haste_Once_Its_Health_Share_Is_Under_30_Percent()
    {
        if (!File.Exists(FightPath(File12)))
        {
            output.WriteLine($"No {File12} in data/fights: nothing to check.");
            return;
        }
        var casts = Sim(File12);
        var before = casts.Where(c => c.HealthShare >= BladeOfCithrelScript.EnrageHealthShare + 0.01).ToList();
        var after = casts.Where(c => c.HealthShare < BladeOfCithrelScript.EnrageHealthShare - 0.01).ToList();
        output.WriteLine($"{casts.Count} casts of {casts.Select(c => c.Blade).Distinct().Count()} Blades: {before.Count} before Enrage, {after.Count} after");
        Assert.NotEmpty(before);
        Assert.NotEmpty(after);
        // Slicing Blades and Ice Breaker have a 1.5 s cast: 1.5 s before, 1.5 / 1.35 = 1.111 s under Enraged.
        Assert.All(before, c => Assert.Equal(1.5, c.Seconds, 2));
        Assert.All(after, c => Assert.Equal(1.111, c.Seconds, 2));
    }
}
