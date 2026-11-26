using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.EmpyreanSands;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// Empyrean Sands' creature scripts (<see cref="SinMagirScript"/>, <see cref="RuinousStarScript"/>,
/// <see cref="TombguardReaverScript"/>) in a sim of a fight's dungeon text (<see cref="WholeFight.ToDungeonFight"/>,
/// <see cref="DungeonReader.FromFight"/>) with <c>incoming_damage=true</c>, <c>deaths=false</c> and the log's party, the log's
/// tank the hero. Times are seconds from the enemy's entry into combat; the logs' from its first damage event.
/// </summary>
public class EmpyreanSandsScriptTests
{
    /// <summary>
    /// One slot cast of an enemy at its start, at its end with Done, or a hit on a member with its Raw amount: its seconds from
    /// the enemy's entry, the ability, its members.
    /// </summary>
    private sealed record Cast(double At, int Ability, int Members, bool Done = false, double Raw = 0)
    {
        /// <summary>True for a cast's start.</summary>
        public bool Started => !Done && Raw == 0;
    }

    private static string FightPath(string name) => Path.Combine(TestPaths.RepositoryRoot, "data", "fights", name);

    /// <summary>
    /// <paramref name="fights"/> sims of whole-fight file <paramref name="file"/>: the slot casts of each enemy named
    /// <paramref name="enemyName"/> in each fight, one list an enemy.
    /// </summary>
    private static List<List<Cast>> Sim(string file, string enemyName, int fights)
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
        var all = new List<List<Cast>>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.FightBegun += ctx =>
            {
                ctx.EnemySpawned += enemy =>
                {
                    if (enemy.Name != enemyName) return;
                    var casts = new List<Cast>();
                    lock (all) all.Add(casts);
                    double entered = ctx.CurrentTime.TotalSeconds;
                    int picked = 0;
                    enemy.SlotCast += (c, _, slot, members) =>
                    {
                        picked = members.Count;
                        casts.Add(new Cast(c.CurrentTime.TotalSeconds - entered, slot.AbilityId, picked));
                    };
                    enemy.SlotCastDone += (c, _, slot) => casts.Add(new Cast(c.CurrentTime.TotalSeconds - entered, slot.AbilityId, picked, Done: true));
                    enemy.SlotHit += (c, _, slot, _, _, amount) => casts.Add(new Cast(c.CurrentTime.TotalSeconds - entered, slot.AbilityId, 1, Raw: amount));
                };
            };
            return hero;
        }, lists);
        sim.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), fights, degreeOfParallelism: 1, fight: options);
        return all;
    }

    /// <summary>
    /// Sin-Magir's casts in the logs of dBgbn8wD1RxL7Kma fight 9, auto attacks aside (begincasts, from its first damage event at
    /// 299.083 s): <c>data/research/tank-healer/wp16-empyrean-sands/</c> has the events.
    /// </summary>
    private static readonly (double At, int Ability)[] LoggedSinMagir =
    [
        (9.655, SinMagirScript.LunarSoulsearId), (24.650, SinMagirScript.PenumbraId), (32.665, SinMagirScript.RuinousStarfallId),
        (39.981, SinMagirScript.LunarSoulsearId), (70.239, SinMagirScript.LunarSoulsearId), (84.797, SinMagirScript.PenumbraId),
        (92.812, SinMagirScript.RuinousStarfallId), (100.261, SinMagirScript.LunarSoulsearId),
    ];

    [Fact]
    public void Sin_Magirs_Penumbra_Queues_Ruinous_Starfall_After_Three_Casts_And_Each_Cast_Is_Within_A_Second_Of_The_Log()
    {
        if (!File.Exists(FightPath("dBgbn8wD1RxL7Kma_fight9.raw.json"))) return;
        var fights = Sim("dBgbn8wD1RxL7Kma_fight9.raw.json", SinMagirGameCreature.NAME, 3);
        Assert.Equal(3, fights.Count);
        foreach (var casts in fights)
        {
            var skills = casts.Where(c => c.Started && c.Ability != 48).Select(c => (c.At, c.Ability)).ToList();
            // Lunar Soulsear at its 10 s initial cooldown and each 30 s (2 s cast, 28 s cooldown from its end); Penumbra at 25 s and
            // 60 s later (committed at its start); Ruinous Starfall 8 s after each Penumbra (2.5 s cast, two more casts and 0.5 s).
            Assert.Equal(
            [
                (10.0, SinMagirScript.LunarSoulsearId), (25.0, SinMagirScript.PenumbraId), (33.0, SinMagirScript.RuinousStarfallId),
                (40.0, SinMagirScript.LunarSoulsearId), (70.0, SinMagirScript.LunarSoulsearId), (85.0, SinMagirScript.PenumbraId),
                (93.0, SinMagirScript.RuinousStarfallId), (100.0, SinMagirScript.LunarSoulsearId),
            ], skills.Take(8).Select(c => (Math.Round(c.At, 3), c.Ability)));
            for (int i = 0; i < LoggedSinMagir.Length; i++) Assert.InRange(skills[i].At - LoggedSinMagir[i].At, -1.0, 1.0);
            // Lunar Soulsear on the tank alone; Penumbra and Ruinous Starfall at no member but by the hit shares.
            Assert.All(casts.Where(c => c.Started && c.Ability == SinMagirScript.LunarSoulsearId), c => Assert.Equal(1, c.Members));
            Assert.All(casts.Where(c => c.Started && c.Ability == SinMagirScript.RuinousStarfallId), c => Assert.Equal(0, c.Members));
        }
    }

    [Fact]
    public void Each_Fought_Ruinous_Star_Erupts_Once_On_Every_Member()
    {
        if (!File.Exists(FightPath("dBgbn8wD1RxL7Kma_fight9.raw.json"))) return;
        var stars = Sim("dBgbn8wD1RxL7Kma_fight9.raw.json", RuinousStarGameCreature.NAME, 2);
        // 20 stars a fight, each erupting at most once on the 4 members. The log has 17 eruptions: its 3 unfought stars are one
        // line of the text with 0.1 s in combat and two in lines of fought stars, so 19 erupt in the sim.
        Assert.Equal(40, stars.Count);
        var eruptions = stars.Select(s => s.Count(c => c.Done)).ToList();
        Assert.Equal(38, eruptions.Sum());
        Assert.All(eruptions, n => Assert.InRange(n, 0, 1));
        Assert.All(stars.SelectMany(s => s).Where(c => c.Done), c => Assert.Equal(4, c.Members));
    }

    [Fact]
    public void A_Stalking_Grim_Gains_A_Blood_Scent_Stack_As_Each_Enemy_In_Combat_With_It_Dies()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Helena", Stamina = 500 })) { Deaths = false };
        ctx.SeedRolls(1);
        ctx.MakeParty([]);
        var grim = ctx.AddEnemy(1, 1, StalkingGrimGameCreature.NAME);
        var first = ctx.AddEnemy(2, 1, "First");
        var second = ctx.AddEnemy(3, 1, "Second");
        ctx.StartEnemyActions(grim, GameCreatures.ById(StalkingGrimGameCreature.ID)!, FellowshipSim.Core.Dungeons.DifficultyScaling.WithDifficulty(46)!);
        ctx.RunUntil(SimTime.FromSeconds(1));
        Assert.Equal(1.0, grim.DamageScale(ctx.CurrentTime), 9);
        ctx.RemoveEnemy(first, died: true);
        ctx.RunUntil(SimTime.FromSeconds(2));
        // One death: 1 + 0.1.
        Assert.Equal(1.1, grim.DamageScale(ctx.CurrentTime), 9);
        ctx.RemoveEnemy(second, died: true);
        ctx.RunUntil(SimTime.FromSeconds(3));
        Assert.Equal(1.2, grim.DamageScale(ctx.CurrentTime), 9);
    }

    [Fact]
    public void In_A_Fight_A_Stalking_Grims_Attack_Grows_A_Tenth_With_Each_Blood_Scent_Stack()
    {
        if (!File.Exists(FightPath("d1LvbCpBWXRM8Hcm_fight14.raw.json"))) return;
        var grims = Sim("d1LvbCpBWXRM8Hcm_fight14.raw.json", StalkingGrimGameCreature.NAME, 1);
        Assert.NotEmpty(grims);
        int stacked = 0;
        foreach (var grim in grims)
        {
            var raws = grim.Where(c => c.Raw > 0 && c.Ability == 2184).Select(c => c.Raw).ToList();
            if (raws.Count == 0) continue;
            // Each Attack is the first one's × (1 + 0.1 a Blood Scent stack) × (1 + 0.2 a Crimson Zealot's Frenzy stack); the first
            // is at neither.
            foreach (double raw in raws)
            {
                double ratio = raw / raws[0];
                bool fits = Enumerable.Range(0, 30).Any(scent => Enumerable.Range(0, 10).Any(frenzy =>
                    Math.Abs((1 + StalkingGrimScript.BloodScentDamageScalePerStack * scent) * (1 + 0.2 * frenzy) - ratio) < 1e-6));
                Assert.True(fits, $"{ratio}");
            }
            if (raws[^1] > raws[0]) stacked++;
        }
        // The log's Grims gain stacks in this fight (Stalking Grim 1: 6 stacks from 114.4 s to 155.2 s).
        Assert.True(stacked > 0);
    }

    [Fact]
    public void A_Crimson_Zealots_Frenzy_Buffs_The_Enemies_In_Combat_And_No_Member()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Helena", Stamina = 500 })) { Deaths = false };
        ctx.SeedRolls(1);
        // No stop of the party's, so the first Frenzy completes: its initial cooldown is 10 to 35 s and its cast 3 s.
        ctx.EnemyTuning = new EnemyAbilityTuning();
        ctx.MakeParty([]);
        var zealot = ctx.AddEnemy(1, 1, CrimsonZealotGameCreature.NAME);
        var other = ctx.AddEnemy(2, 1, "Other");
        double? buffedAt = null;
        zealot.SlotCastDone += (c, _, slot) =>
        {
            if (slot.AbilityId == CrimsonZealotScript.FrenzyId) buffedAt ??= c.CurrentTime.TotalSeconds;
        };
        ctx.StartEnemyActions(zealot, GameCreatures.ById(CrimsonZealotGameCreature.ID)!, FellowshipSim.Core.Dungeons.DifficultyScaling.WithDifficulty(46)!);
        while (buffedAt == null && ctx.CurrentTime < SimTime.FromSeconds(40)) ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(0.1));
        Assert.NotNull(buffedAt);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(0.1));
        // Each enemy in combat 1.2 for 8 s, the party's members nothing.
        Assert.Equal(1.2, other.DamageScale(ctx.CurrentTime), 9);
        Assert.Equal(1.2, zealot.DamageScale(ctx.CurrentTime), 9);
        Assert.DoesNotContain(ctx.Party, m => m.Actor.Auras.Fold(StatType.DamageScale, 1.0, ctx.CurrentTime) != 1.0);
        ctx.RunUntil(SimTime.FromSeconds(buffedAt.Value + 8.2));
        Assert.Equal(1.0, other.DamageScale(ctx.CurrentTime), 9);
    }

    [Fact]
    public void A_Tombguard_Reaver_Casts_Nothing_For_A_Second_After_Its_Whirlwind_Channel()
    {
        if (!File.Exists(FightPath("b649dhNptyW132Tm_fight5.raw.json"))) return;
        var reavers = Sim("b649dhNptyW132Tm_fight5.raw.json", TombguardReaverGameCreature.NAME, 2).Select(r => r.Where(c => c.Started).ToList()).ToList();
        int whirlwinds = 0;
        foreach (var casts in reavers)
        {
            for (int i = 0; i < casts.Count - 1; i++)
            {
                if (casts[i].Ability != TombguardReaverScript.WhirlwindId) continue;
                whirlwinds++;
                // 1.5 s cast, 4 s channel, then the 1 s delay.
                Assert.True(casts[i + 1].At - casts[i].At >= 6.5 - 1e-6, $"{casts[i + 1].At - casts[i].At}");
            }
        }
        Assert.True(whirlwinds > 0);
    }
}
