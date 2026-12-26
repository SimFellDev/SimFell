using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class DamagePatternTests(ITestOutputHelper output)
{
    private sealed class PatternHero(GameHeroRecord record) : Hero
    {
        private readonly GameHeroRecord _record = record;

        public override MainStat MainStat => MainStat.Strength;

        public override GameHeroRecord Record => _record;

        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];

        public static PatternHero Create(GameHeroRecord record)
        {
            var hero = new PatternHero(record);
            hero.Initialize();
            hero.FightBegun += _ => hero.Auras.Remove(TankReducedIncomingDamage.Aura, SimTime.Zero);
            return hero;
        }

        public override void Initialize() => Abilities.Add(new WaitAbility(this));

        public override void ResetForIteration() => ResetCombatState();
    }

    private sealed class WaitAbility : Ability
    {
        public WaitAbility(Hero owner) : base(owner, 1, "Wait")
        {
            TargetKind = AbilityTargetKind.Enemy;
            SetCooldown(1);
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
    }

    private static readonly GameHeroRecord Vigour = GameHeroData.ByName("Vigour")!;

    private static readonly GameHeroRecord Unavoiding = GameHeroData.ByName("Helena")! with { DodgeChance = 0, ParryChance = 0, BlockChance = 0 };

    private static readonly PartyMemberSpec[] Party =
    [
        new("Tanky", Role.Tank, "Helena", 600, 700, new DamageTakenShares(0.1, 0.2, 0.3)),
        new("Archer", Role.Dps, "Elarion", 450, 300),
        new("Blades", Role.Dps, "Mara", 450, 300),
    ];

    private sealed record Taken(int Fight, double At, PartyMember Member, IncomingHit Hit, DamageTaken Result);

    private readonly record struct DifficultyScale(int Difficulty, double Scale);

    private readonly record struct FightMoment(int Fight, double At);

    private readonly record struct KindMembers(string Name, int Members);

    private readonly record struct DungeonHit(double At, string Name, string Enemy, bool Dead);

    private static IncomingHitKind Kind(string name = "hit", IncomingHitTarget target = IncomingHitTarget.Tank, double amount = 100, double interval = 2,
        string preset = "EnemyMagicalDirect", DamageSchool school = DamageSchool.Magic) =>
        new(name, target, school, preset, amount, interval, Spread: 0, IntervalSpread: 0);

    private static List<Taken> Fights(DamagePattern pattern, int fights, double seconds, GameHeroRecord record, IReadOnlyList<PartyMemberSpec> party,
        int difficulty = 47, Action<SimulationContext>? setup = null)
    {
        var taken = new List<Taken>();
        for (var fight = 1; fight <= fights; fight++)
        {
            var hero = PatternHero.Create(record);
            hero.Stats.Stamina = 500;
            hero.Stats.Armor = 700;
            var ctx = new SimulationContext(hero) { Deaths = false };
            ctx.SeedRolls(FightSeeds.Of(fight)[0]);
            hero.ResetForIteration();
            hero.BeginFight(ctx);
            ctx.MakeParty(party);
            ctx.FightEnd = SimTime.FromSeconds(seconds);
            var dummy = ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 100_000_000);
            dummy.IsTrainingDummy = true;
            ctx.Player.CurrentTarget = dummy;
            var capturedFight = fight;
            foreach (var member in ctx.Party) member.DamageTaken += (m, result, hit, c) => taken.Add(new Taken(capturedFight, c.CurrentTime.TotalSeconds, m, hit, result));
            setup?.Invoke(ctx);
            DamagePatternHits.BeginTraining(ctx, pattern, dummy, DifficultyScaling.WithDifficulty(difficulty)!);
            ctx.RunUntil(SimTime.FromSeconds(seconds), null);
        }
        return taken;
    }

    private static DamagePattern Of(params IncomingHitKind[] kinds) => DamagePattern.Default with { Hits = kinds };

    private const double DifficultyScale47 = 266.94;

    [Fact]
    public void A_Kinds_Events_Are_An_Interval_Apart_And_The_First_Is_At_First()
    {
        var plain = Fights(Of(Kind(interval: 2)), 1, 9, Vigour, Party);
        Assert.Equal([2.0, 4, 6, 8], plain.Select(t => t.At));
        var first = Fights(Of(Kind(interval: 2) with { First = 0.5 }), 1, 9, Vigour, Party);
        Assert.Equal([0.5, 2.5, 4.5, 6.5, 8.5], first.Select(t => t.At));

        var spread = Fights(Of(Kind(interval: 2) with { IntervalSpread = 0.2 }), 1000, 2.5, Vigour, Party);
        var firsts = spread.GroupBy(t => t.Fight).Select(g => g.Min(t => t.At)).ToList();
        Assert.Equal(1000, firsts.Count);
        Assert.InRange(firsts.Min(), 1.8 - 0.001, 1.81);
        Assert.InRange(firsts.Max(), 2.19, 2.2 + 0.001);
    }

    [Fact]
    public void A_Kinds_Hits_Over_1000_Fights_Are_The_Fights_Seconds_Over_Its_Interval()
    {
        const int fights = 1000;
        const double seconds = 300;
        var taken = Fights(Of(Kind(interval: 7.5) with { IntervalSpread = 0.2, Spread = 0.2 }), fights, seconds, Vigour, Party);
        var expected = seconds / 7.5 - 0.5;
        output.WriteLine($"{taken.Count / (double)fights:F3} hits a fight against {expected:F3}; mean amount {taken.Average(t => t.Hit.Amount):F2}");
        Assert.InRange(taken.Count / (double)fights, expected * 0.995, expected * 1.005);
        Assert.InRange(taken.Average(t => t.Hit.Amount), 100 * DifficultyScale47 * 0.998, 100 * DifficultyScale47 * 1.002);
        Assert.InRange(taken.Min(t => t.Hit.Amount) / (100 * DifficultyScale47), 0.9, 0.905);
        Assert.InRange(taken.Max(t => t.Hit.Amount) / (100 * DifficultyScale47), 1.095, 1.1);
    }

    [Fact]
    public void A_Log_Normal_Roll_Has_A_Mean_Of_One_And_Its_Sigmas_Tail()
    {
        const int draws = 100_000;
        const double sigma = 1.0;
        var rng = new SimulationRng(7);
        var rolls = Enumerable.Range(0, draws).Select(_ => IncomingRolls.LogNormal(rng, sigma)).Order().ToList();
        var mean = rolls.Average();
        var coefficientOfVariation = Math.Sqrt(rolls.Sum(r => (r - mean) * (r - mean)) / (draws - 1)) / mean;
        var median = rolls[draws / 2];
        var ninetyNinthPercentile = rolls[(int)(0.99 * draws)];
        output.WriteLine($"mean {mean:F4}, CV {coefficientOfVariation:F3}, median {median:F4}, p99 {ninetyNinthPercentile:F3}");
        Assert.InRange(mean, 0.995, 1.005);
        Assert.InRange(median, 0.6065 * 0.98, 0.6065 * 1.02);
        Assert.InRange(ninetyNinthPercentile, 6.211 * 0.97, 6.211 * 1.03);
        Assert.InRange(coefficientOfVariation, 1.3108 * 0.95, 1.3108 * 1.05);
        Assert.All(rolls, r => Assert.True(r > 0));
        Assert.Equal(1.0, IncomingRolls.LogNormal(rng, 0));

        var spread = Enumerable.Range(0, draws).Select(_ => IncomingRolls.Spread(rng, 2)).ToList();
        Assert.InRange(spread.Average(), 0.995, 1.005);
        Assert.InRange(spread.Min(), 0, 0.001);
        Assert.InRange(spread.Max(), 1.999, 2);
    }

    [Fact]
    public void An_Interval_Sigmas_Events_Keep_The_Interval_As_Their_Mean_Gap()
    {
        const int fights = 2000;
        const double seconds = 300, sigma = 1.0;
        var taken = Fights(Of(Kind(interval: 7.5) with { IntervalSpread = null, IntervalSigma = sigma }), fights, seconds, Vigour, Party);
        var expected = seconds / 7.5 + (Math.Exp(sigma * sigma) - 2) / 2;
        var gaps = taken.GroupBy(t => t.Fight).SelectMany(g => g.Select(t => t.At).Zip(g.Select(t => t.At).Skip(1), (a, b) => b - a)).ToList();
        output.WriteLine($"{taken.Count / (double)fights:F3} hits a fight against {expected:F3}; {gaps.Count(g => g < 7.5 * 0.6065):N0} of {gaps.Count:N0} gaps under the median");
        Assert.InRange(taken.Count / (double)fights, expected * 0.99, expected * 1.01);
        Assert.InRange(gaps.Count(g => g < 7.5 * 0.6065) / (double)gaps.Count, 0.49, 0.53);
    }

    private static readonly AuraDef HalfSpeed = AuraDef.Internal("Half Speed", 0, 1, StatModifier.Divided(StatType.AttackSpeed, 2));

    [Fact]
    public void An_Auto_Attack_Lines_Interval_Is_Over_Its_Enemys_Attack_Speed_And_Another_Lines_Keeps_Its_Cadence()
    {
        void Slow(SimulationContext ctx) => ctx.AllEnemies[0].Auras.Apply(HalfSpeed, ctx.CurrentTime);
        var swings = Fights(Of(Kind("swing", interval: 2) with { AutoAttack = true }, Kind("buster", interval: 2)), 1, 9, Vigour, Party, setup: Slow);
        Assert.Equal([4.0, 8], swings.Where(t => t.Hit.AbilityName == "swing").Select(t => t.At));
        Assert.Equal([2.0, 4, 6, 8], swings.Where(t => t.Hit.AbilityName == "buster").Select(t => t.At));
    }

    [Fact]
    public void A_Trash_Auto_Attack_Lines_Speed_Is_The_Mean_Of_Its_Active_Enemies()
    {
        void SlowOne(SimulationContext ctx)
        {
            var slowed = ctx.AddEnemy(102, 1, "Training Dummy 2", maxHealth: 100_000_000);
            slowed.Auras.Apply(AuraDef.Internal("Slow", 0, 1, StatModifier.More(StatType.AttackSpeed, 0.6)), ctx.CurrentTime);
        }
        var swings = Fights(Of(Kind("swing", interval: 2) with { AutoAttack = true }), 1, 9, Vigour, Party, setup: SlowOne);
        Assert.Equal([2.5, 5, 7.5], swings.Select(t => t.At));
    }

    [Fact]
    public void A_Burst_Is_Its_Casts_A_Gap_Apart()
    {
        var taken = Fights(Of(Kind(interval: 10) with { Burst = 3, BurstGap = 0.5 }), 1, 25, Vigour, Party);
        Assert.Equal([10.0, 10.5, 11, 20, 20.5, 21], taken.Select(t => t.At));
    }

    [Fact]
    public void A_Damage_Over_Time_Ticks_Its_Duration_And_A_Cast_Refreshes_It()
    {
        var dot = Kind(interval: 10, preset: "EnemyMagicalOT") with { Period = 1, Duration = 3 };
        var once = Fights(Of(dot), 1, 15, Vigour, Party);
        Assert.Equal([11.0, 12, 13], once.Select(t => t.At));
        Assert.All(once, t => Assert.True(t.Hit.Periodic));
        Assert.All(once, t => Assert.Equal(100 * DifficultyScale47 * 0.3, t.Result.Amount, 6));

        var refreshed = Fights(Of(dot with { Interval = 2 }), 1, 10.5, Vigour, Party);
        Assert.Equal([3.0, 4, 5, 6, 7, 8, 9, 10], refreshed.Select(t => t.At));
    }

    [Fact]
    public void An_Amount_Is_The_Base_Amount_Times_The_Difficultys_Damage_Scale_And_The_Scale()
    {
        foreach (var (difficulty, scale) in new[] { new DifficultyScale(35, 150.6), new DifficultyScale(47, 266.94) })
        {
            var taken = Fights(Of(Kind()) with { Scale = 1.5 }, 1, 3, Vigour, Party, difficulty);
            Assert.Equal(100 * scale * 1.5, Assert.Single(taken).Hit.Amount, 6);
        }
        Assert.Empty(Fights(Of(Kind()) with { Scale = 0 }, 5, 30, Vigour, Party));
        Assert.Empty(Fights(DamagePattern.None, 5, 30, Vigour, Party));
        Assert.Empty(Fights(Of(Kind(amount: 0)), 5, 30, Vigour, Party));
    }

    [Fact]
    public void Each_Target_Picks_Its_Members_Over_1000_Fights_Of_A_Healers_Sim()
    {
        var pattern = Of(Kind("tank", IncomingHitTarget.Tank), Kind("all", IncomingHitTarget.All), Kind("random1", IncomingHitTarget.Random),
            Kind("random2", IncomingHitTarget.Random) with { Count = 2 }, Kind("not_tank", IncomingHitTarget.NotTank),
            Kind("not_tank2", IncomingHitTarget.NotTank) with { Count = 2 });
        var taken = Fights(pattern, 1000, 20.5, Vigour, Party);
        var casts = 1000 * 10;
        var byKind = taken.GroupBy(t => t.Hit.AbilityName).ToDictionary(g => g.Key, g => g.ToList());

        Assert.All(byKind["tank"], t => Assert.Equal("Tanky", t.Member.Spec.Name));
        Assert.Equal(casts, byKind["tank"].Count);
        Assert.Equal(casts * 4, byKind["all"].Count);
        Assert.All(byKind["all"].GroupBy(t => new FightMoment(t.Fight, t.At)), g => Assert.Equal(4, g.Select(t => t.Member).Distinct().Count()));
        Assert.Equal(casts, byKind["random1"].Count);
        Assert.Equal(casts * 2, byKind["random2"].Count);
        Assert.All(byKind["random2"].GroupBy(t => new FightMoment(t.Fight, t.At)), g => Assert.Equal(2, g.Select(t => t.Member).Distinct().Count()));
        Assert.DoesNotContain(byKind["not_tank"].Concat(byKind["not_tank2"]), t => t.Member.Spec.Role == Role.Tank);
        Assert.Equal(casts * 2, byKind["not_tank2"].Count);
        foreach (var (name, members) in new[] { new KindMembers("random1", 4), new KindMembers("random2", 4), new KindMembers("not_tank", 3), new KindMembers("not_tank2", 3) })
        {
            foreach (var member in byKind[name].GroupBy(t => t.Member.Spec.Name))
            {
                var share = member.Count() / (double)byKind[name].Count;
                output.WriteLine($"{name}: {member.Key} {share:F4}");
                Assert.InRange(share, 1.0 / members - 0.015, 1.0 / members + 0.015);
            }
            Assert.Equal(members, byKind[name].Select(t => t.Member.Spec.Name).Distinct().Count());
        }
    }

    [Fact]
    public void In_A_Tanks_Sim_A_Random_Pick_Of_Another_Member_Hits_No_One()
    {
        var pattern = Of(Kind("tank", IncomingHitTarget.Tank), Kind("all", IncomingHitTarget.All), Kind("random1", IncomingHitTarget.Random),
            Kind("not_tank", IncomingHitTarget.NotTank));
        var taken = Fights(pattern, 1000, 20.5, Unavoiding, [new("Mender", Role.Healer, "Vigour", 450, 300), Party[1], Party[2]]);
        Assert.All(taken, t => Assert.True(t.Member.IsHero));
        Assert.Equal(10_000, taken.Count(t => t.Hit.AbilityName == "tank"));
        Assert.Equal(10_000, taken.Count(t => t.Hit.AbilityName == "all"));
        var share = taken.Count(t => t.Hit.AbilityName == "random1") / 10_000.0;
        output.WriteLine($"the hero's share of random1's casts {share:F4}");
        Assert.InRange(share, 0.235, 0.265);
        Assert.DoesNotContain(taken, t => t.Hit.AbilityName == "not_tank");
    }

    [Fact]
    public void A_Kind_With_No_Living_Member_Of_Its_Target_Has_No_Hit()
    {
        var taken = Fights(Of(Kind("tank", IncomingHitTarget.Tank)), 5, 20, Vigour, [Party[1], Party[2]]);
        Assert.Empty(taken);
    }

    [Fact]
    public void A_Tank_Heros_Hit_Takes_Its_Formula_Once()
    {
        var taken = Fights(Of(Kind("physical", preset: "EnemyPhysicalDirect", school: DamageSchool.Physical), Kind("magic")), 1, 3, Unavoiding, []);
        var raw = 100 * DifficultyScale47;
        var physical = taken.Single(t => t.Hit.AbilityName == "physical");
        var magic = taken.Single(t => t.Hit.AbilityName == "magic");
        Assert.Equal(raw, physical.Result.Unmitigated, 6);
        Assert.Equal(raw * DamageTakenFormula.ArmorMultiplier(700), physical.Result.Amount, 6);
        Assert.Equal(raw, magic.Result.Amount, 6);
    }

    [Fact]
    public void A_Tank_Members_Hit_Is_Its_Share_Once()
    {
        var taken = Fights(Of(Kind("physical", preset: "EnemyPhysicalDirect", school: DamageSchool.Physical), Kind("magic"),
            Kind("auto", preset: "EnemyPhysicalAutoAttack", school: DamageSchool.Physical)), 1, 3, Vigour, Party);
        var raw = 100 * DifficultyScale47;
        Assert.Equal(raw * 0.2, taken.Single(t => t.Hit.AbilityName == "physical").Result.Amount, 6);
        Assert.Equal(raw * 0.3, taken.Single(t => t.Hit.AbilityName == "magic").Result.Amount, 6);
        Assert.Equal(raw * 0.1, taken.Single(t => t.Hit.AbilityName == "auto").Result.Amount, 6);
    }

    [Fact]
    public void A_Dps_Members_Hit_Takes_Its_Own_Share_And_Its_Armor_Once()
    {
        var share = DpsMemberDamageTaken.For(GameHeroData.ByName("Elarion"));
        var party = new PartyMemberSpec[] { new("Archer", Role.Dps, "Elarion", 450, 539, OwnDamageTaken: share) };
        var taken = Fights(Of(Kind("physical", IncomingHitTarget.NotTank, preset: "EnemyPhysicalArea", school: DamageSchool.Physical),
            Kind("magic", IncomingHitTarget.NotTank)), 5, 3, Vigour, party, setup: ctx => ctx.HeroMember.Health.Restore(0, ctx));
        var raw = 100 * DifficultyScale47;
        var archer = taken.Where(t => t.Member.Spec.Name == "Archer").ToList();
        foreach (var archerHit in archer)
        {
            var expected = archerHit.Hit.AbilityName == "physical" ? raw * DamageTakenFormula.ArmorMultiplier(539) * share : raw * share;
            Assert.Equal(expected, archerHit.Result.Amount, 6);
        }
        Assert.NotEmpty(archer);
        Assert.All(taken.Where(t => t.Member.IsHero && t.Hit.AbilityName == "magic"), t => Assert.Equal(raw, t.Result.Amount, 6));
    }

    [Fact]
    public void A_Healer_Member_And_A_Helena_Members_Auras_Act_Once()
    {
        var effect = TankMemberEffects.For(GameHeroData.ByName("Helena"))!;
        var party = new PartyMemberSpec[] { new("Tanky", Role.Tank, "Helena", 600, 700, new DamageTakenShares(0.1, 0.2, 0.3)), new("Mender", Role.Healer, "Vigour", 450, 300) };
        var taken = Fights(Of(Kind("magic", IncomingHitTarget.All)), 1, 3, Vigour, party);
        var raw = 100 * DifficultyScale47;
        Assert.Equal(raw * effect.AllyDamageTaken * effect.AllyMagicDamageTaken, taken.Single(t => t.Member.Spec.Name == "Mender").Result.Amount, 6);
        Assert.Equal(raw * effect.AllyDamageTaken * effect.AllyMagicDamageTaken, taken.Single(t => t.Member.IsHero).Result.Amount, 6);
        Assert.Equal(raw * 0.3, taken.Single(t => t.Member.Spec.Name == "Tanky").Result.Amount, 6);
    }

    private static readonly DungeonProfile TwoPulls = DungeonProfile.Parse(
        "dungeon=Test\ndifficulty=10\ntime_limit=600\n"
        + "pull.1=/duration=30\npull.1+=/count=2,name=Imp,hit_points=100000\n"
        + "pull.2=/duration=30,downtime=10\npull.2+=/boss.1,name=Big Imp,hit_points=1000000\n");

    private static List<DungeonHit> Dungeon(DamagePattern pattern, GameHeroRecord record, DungeonProfile dungeon,
        bool deaths = false, int fights = 1)
    {
        var hits = new List<DungeonHit>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = PatternHero.Create(record);
            hero.Stats.Stamina = 500;
            hero.Stats.Armor = 700;
            hero.OnDamageTaken += (_, hit, ctx) => hits.Add(new DungeonHit(Math.Round(ctx.CurrentTime.TotalSeconds, 3), hit.AbilityName, hit.Enemy.Name, ctx.HeroMember.Health.IsDead));
            return hero;
        }, AplParser.ParseScript("actions=wait"));
        sim.Run(SimTime.FromSeconds(600), fights, degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon) { IncomingDamage = true, Deaths = deaths, Pattern = pattern, Party = [] }, seeds: FightSeeds.Of(1));
        return hits;
    }

    [Fact]
    public void A_Dungeon_Fight_Has_Its_Boss_Lines_In_A_Boss_Window_And_Its_Trash_Lines_Outside_It()
    {
        var hits = Dungeon(Of(Kind("boss", IncomingHitTarget.All) with { Interval = 1, Phase = IncomingHitPhase.Boss },
            Kind("trash", IncomingHitTarget.All) with { Interval = 1, Phase = IncomingHitPhase.Trash }, Kind("any", IncomingHitTarget.All) with { Interval = 1 }),
            Vigour, TwoPulls);
        var boss = hits.Where(h => h.Name == "boss").Select(h => h.At).ToList();
        var trash = hits.Where(h => h.Name == "trash").Select(h => h.At).ToList();
        var any = hits.Where(h => h.Name == "any").Select(h => h.At).ToList();
        output.WriteLine($"boss {boss.Min()}..{boss.Max()} ({boss.Count}); trash {trash.Min()}..{trash.Max()} ({trash.Count}); any {any.Count}");
        Assert.Equal(Enumerable.Range(1, 29).Select(i => (double)i), trash);
        Assert.Equal(Enumerable.Range(41, 29).Select(i => (double)i), boss);
        Assert.Equal([.. Enumerable.Range(1, 29).Select(i => (double)i), .. Enumerable.Range(40, 30).Select(i => (double)i)], any);
        Assert.All(hits.Where(h => h.At >= 40), h => Assert.Equal("Big Imp", h.Enemy));
        Assert.All(hits.Where(h => h.At < 40), h => Assert.Equal("Imp", h.Enemy));
    }

    [Fact]
    public void A_Kinds_Wait_Outside_Its_Phase_Carries_Into_Its_Next_Window()
    {
        var dungeon = DungeonProfile.Parse("dungeon=Test\ndifficulty=10\ntime_limit=600\n"
            + "pull.1=/duration=30\npull.1+=/count=1,name=Imp,hit_points=100000\n"
            + "pull.2=/duration=30,downtime=10\npull.2+=/boss.1,name=Big Imp,hit_points=1000000\n"
            + "pull.3=/duration=40,downtime=20\npull.3+=/count=1,name=Imp,hit_points=100000\n");
        var hits = Dungeon(Of(Kind("trash", IncomingHitTarget.All) with { Interval = 20, Phase = IncomingHitPhase.Trash }), Vigour, dungeon);
        Assert.Equal([20.0, 100, 120], hits.Select(h => h.At));
    }

    [Fact]
    public void Lethal_Hits_Leave_The_Pattern_Running()
    {
        var hits = Dungeon(Of(Kind("kill", IncomingHitTarget.All, amount: 1_000_000, interval: 1), Kind("small", IncomingHitTarget.All, amount: 1, interval: 0.25)),
            Vigour, TwoPulls with { Pulls = [TwoPulls.Pulls[0] with { DurationSeconds = 30 }] }, deaths: true);
        var kills = hits.Where(h => h.Name == "kill").Select(h => h.At).ToList();
        output.WriteLine(string.Join(", ", kills.Take(4)));
        Assert.Equal(Enumerable.Range(1, 29).Select(i => (double)i), kills);
        Assert.Equal(119, hits.Count(h => h.Name == "small"));
        Assert.All(hits, h => Assert.False(h.Dead));
    }

    [Fact]
    public void A_Dps_Heros_Dungeon_Fight_Has_No_Pattern()
    {
        var rime = GameHeroData.ByName("Rime")!;
        Assert.Empty(Dungeon(Of(Kind(target: IncomingHitTarget.All)), rime, TwoPulls));
    }

    [Fact]
    public void The_Default_List_Has_Its_Lines_And_Base_Damage_A_Second()
    {
        var hits = DamagePatternDefaults.Hits;
        Assert.Equal(20, hits.Count);
        Assert.Equal(12, hits.Count(h => h.Phase == IncomingHitPhase.Boss));
        Assert.Equal(8, hits.Count(h => h.Phase == IncomingHitPhase.Trash));
        Assert.Equal(hits.Count, hits.Select(h => h.Name).Distinct().Count());
        Assert.All(hits, h => Assert.Contains(PatternReader.KindNames,
            kind => PatternReader.LineName(kind, h.Target, h.Count, h.Phase, kind == PatternReader.TankBuster ? h.School : null) == h.Name));
        double Rate(IncomingHitKind kind) => kind.Amount * (kind.Target == IncomingHitTarget.All ? 4 : kind.Count) * kind.HitsAnEvent / kind.Interval;
        var total = (hits.Where(h => h.Phase == IncomingHitPhase.Boss).Sum(Rate) * 11_079 + hits.Where(h => h.Phase == IncomingHitPhase.Trash).Sum(Rate) * 19_512) / 30_591;
        output.WriteLine($"{total:F2} base a second");
        Assert.InRange(total, 492.28 * 0.995, 492.28 * 1.005);
        Assert.Equal(DamagePatternDefaults.Hits, DamagePattern.Default.Kinds);
        Assert.All(hits, h => Assert.True(h.Spread is >= 0 and <= 2 && h.IntervalSigma is > 0 and <= 3 && h.IntervalSpread == null));
    }

    [Fact]
    public void Incoming_Hit_In_Is_The_Seconds_To_The_Next_Hit_Of_Its_Lines_From_Its_Warning_On()
    {
        Assert.Equal(1.5, DamagePatternRun.WarningSeconds);
        var hero = PatternHero.Create(Unavoiding);
        hero.Stats.Stamina = 500;
        var ctx = new SimulationContext(hero) { Deaths = false };
        ctx.SeedRolls(FightSeeds.Of(1)[0]);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        ctx.MakeParty(Party);
        ctx.FightEnd = SimTime.FromSeconds(30);
        var dummy = ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 100_000_000);
        dummy.IsTrainingDummy = true;
        ctx.Player.CurrentTarget = dummy;
        var buster = BoundExpression.Bind(AplParser.ParseExpression("incoming_hit.tank_buster.in"), hero);
        double Read(string path) => BoundExpression.Bind(AplParser.ParseExpression(path), hero).EvaluateNumeric(ctx);
        Assert.Equal(PropertyExpression.NeverIn, buster.EvaluateNumeric(ctx));

        DamagePatternHits.BeginTraining(ctx, Of(Kind("tank_buster", interval: 5), Kind("tank_buster", interval: 7) with { First = 3 },
            Kind("trash_hit", interval: 1) with { Phase = IncomingHitPhase.Trash }), dummy, DifficultyScaling.WithDifficulty(47)!);
        Assert.Equal(PropertyExpression.NeverIn, buster.EvaluateNumeric(ctx));
        var soon = BoundExpression.Bind(AplParser.ParseExpression("incoming_hit.tank_buster.in<1"), hero);
        Assert.False(soon.Evaluate(ctx));
        Assert.InRange(soon.NextChange(ctx).TotalSeconds, 1.5 - 0.002, 1.5 + 0.002);
        ctx.RunUntil(SimTime.FromSeconds(1));
        Assert.Equal(PropertyExpression.NeverIn, buster.EvaluateNumeric(ctx));
        ctx.RunUntil(SimTime.FromSeconds(1.5));
        Assert.Equal(1.5, buster.EvaluateNumeric(ctx), 9);
        Assert.InRange(soon.NextChange(ctx).TotalSeconds, 2 - 0.002, 2 + 0.002);
        ctx.RunUntil(SimTime.FromSeconds(3));
        Assert.Equal(PropertyExpression.NeverIn, buster.EvaluateNumeric(ctx));
        ctx.RunUntil(SimTime.FromSeconds(4));
        Assert.Equal(1, buster.EvaluateNumeric(ctx), 9);
        ctx.RunUntil(SimTime.FromSeconds(5));
        Assert.Equal(PropertyExpression.NeverIn, buster.EvaluateNumeric(ctx));
        Assert.Equal(PropertyExpression.NeverIn, Read("incoming_hit.trash_hit.in"));
        Assert.Equal(PropertyExpression.NeverIn, Read("incoming_hit.no_such_hit.in"));
    }

    [Fact]
    public void A_Training_Fight_Through_The_Simulator_Has_A_Row_For_Each_Kind_Name()
    {
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = PatternHero.Create(Vigour);
            hero.Stats.Stamina = 500;
            return hero;
        }, AplParser.ParseScript("actions=wait"));
        var result = sim.Run(SimTime.FromSeconds(600), 5, 3, degreeOfParallelism: 1, fight: new FightOptions { IncomingDamage = true, Deaths = false, Party = Party }, seeds: FightSeeds.Of(1));
        Assert.Equal(DamagePatternDefaults.Hits.Where(h => h.Phase != IncomingHitPhase.Trash).Select(h => h.Name).Order(StringComparer.Ordinal),
            result.PartyDamageTaken!.ByAbility.Select(r => r.Name).Distinct().Order(StringComparer.Ordinal));
        Assert.All(result.PartyDamageTaken.ByAbility, r => Assert.Equal("Training Dummy 1", r.Creature));
    }
}
