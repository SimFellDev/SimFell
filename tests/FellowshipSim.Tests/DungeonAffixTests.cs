using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class DungeonAffixTests
{
    private static CharacterBuild Build(string hero) => JsonSerializer.Deserialize<CharacterBuild>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{hero.ToLowerInvariant()}_character.json")))!;

    private sealed record Hit(double Time, EnemyTarget Target, int AbilityId, bool Casting, double Incoming);

    private readonly record struct CastChange(double Time, EnemyTarget Enemy, bool Casting);

    private readonly record struct CastToggle(double Time, bool Casting);

    private readonly record struct AuraSample(double Time, double CritChance, int Fury, int Shield, int Residue, int ResidueMax);

    private readonly record struct ExsanguinateDamage(double Damage, EnemyTarget Target);

    private readonly record struct ExsanguinateHit(double Amount, EnemyTarget Target, double Incoming);

    private readonly record struct AbilityCast(int Fight, string Ability, double Reduction, double Cooldown);

    private readonly record struct CastsResult(List<AbilityCast> Casts, Hero Hero);

    private readonly record struct IceBlitzCast(int Fight, double Rate, double Seconds);

    private readonly record struct SpiritGain(int Fight, double Time, double Amount);

    private readonly record struct RimeFightLog(List<IceBlitzCast> IceBlitz, List<SpiritGain> Spirit);

    private sealed record FightLog(List<Hit> Hits, List<CastChange> Casts, List<double> Interrupts, List<EnemyTarget> Deaths,
        List<AuraSample> Auras, Hero Hero);

    private static FightLog Fight(DungeonProfile dungeon, string actions, string hero = "Gunde", int seed = 1)
    {
        var hits = new List<Hit>();
        var casts = new List<CastChange>();
        var interrupts = new List<double>();
        var deaths = new List<EnemyTarget>();
        var auras = new List<AuraSample>();
        Hero? made = null;
        var simulator = new MonteCarloSimulator(() =>
        {
            var imported = HeroImporter.Import(Build(hero));
            made = imported;
            var watched = new HashSet<EnemyTarget>(ReferenceEqualityComparer.Instance);
            imported.OnDamageDealt += (in DamageContext hit) =>
            {
                if (hit.Target is not { } target) return;
                var now = hit.Timestamp;
                hits.Add(new Hit(now.TotalSeconds, target, hit.AbilityId, target.IsCasting, target.Auras.Fold(StatType.IncomingDamageMultiplier, 1.0, now)));
                var residue = AnomalousOrbs.Residue.Values.Select(def => imported.Auras.GetStacks(def, now)).ToList();
                auras.Add(new AuraSample(now.TotalSeconds, imported.CritChance(now), imported.Auras.GetStacks(StormShield.StormsFury, now), imported.Auras.GetStacks(StormShield.Shield, now), residue.Sum(), residue.Max()));
                if (watched.Add(target))
                {
                    if (target.IsCasting) casts.Add(new CastChange(target.CastStart.TotalSeconds, target, true));
                    target.CastChanged += (c, e) => casts.Add(new CastChange(c.CurrentTime.TotalSeconds, e, e.IsCasting));
                }
            };
            imported.OnInterrupt += (ctx, _, _) => interrupts.Add(ctx.CurrentTime.TotalSeconds);
            imported.OnEnemyDefeated += (_, e) => deaths.Add(e);
            return imported;
        }, AplParser.ParseScript(actions));
        simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations: 1, seeds: FightSeeds.Of(seed), degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon));
        return new FightLog(hits, casts, interrupts, deaths, auras, made!);
    }

    private const string Attacks = "actions=switch_target,target_if=target.is_priority\nactions+=/attack";

    private static DungeonProfile Dungeon(string pulls, string affixes = "anomalous_orbs") =>
        DungeonProfile.Parse($"dungeon=Test\ndifficulty=1\ntime_limit=600\naffixes={affixes}\n{pulls}");

    private static string OrbPull(double dies = 30) =>
        $"pull.1=/duration=60\npull.1+=/count=2,name=Trash Mob,hit_points=100000\npull.1+=/count=1,name={AnomalousOrbs.OrbName},dies={dies}";

    [Fact]
    public void The_Affixes_Key_Reads_Back_From_Its_Text()
    {
        Assert.Equal(["vayrs_legacy", "ashas_regret", "blood_shards", "challenge", "binding_ice", "empowered_minions", "meteor_rain", "stone_skin",
            "ultimatum", "shadow_lords_trial", "ghorn_the_avalanche", "eira_the_white_witch", "anomalous_orbs", "storm_shield", "beguilers_presence", "storm_surge", "greater_warpstones"], DungeonAffix.All.Select(a => a.Key));
        Assert.Contains(DungeonProfile.AffixesKey, DungeonProfile.Keys);
        var dungeon = Dungeon("pull.1=/duration=30,count=1,name=Imp,hit_points=900", "anomalous_orbs,storm_shield");
        Assert.Equal(["anomalous_orbs", "storm_shield"], dungeon.Affixes);
        Assert.Contains("\naffixes=anomalous_orbs,storm_shield\n", dungeon.Format());
        Assert.Equal(dungeon.Format(), DungeonProfile.Parse(dungeon.Format()).Format());
        Assert.Equal(dungeon.Affixes, DungeonProfile.Parse(dungeon.Format()).Affixes);

        var none = DungeonProfile.Parse("dungeon=Test\npull.1=/duration=30,count=1,name=Imp,hit_points=900");
        Assert.Empty(none.Affixes);
        Assert.DoesNotContain("affixes", none.Format());
        var problem = Assert.ThrowsAny<FormatException>(() => Dungeon("pull.1=/duration=30,count=1,name=Imp,hit_points=900", "truesight"));
        Assert.Contains("'truesight' is not a dungeon affix", problem.Message);
        Assert.ThrowsAny<FormatException>(() => Dungeon("pull.1=/duration=30,count=1,name=Imp,hit_points=900", "storm_shield,storm_shield"));
    }

    [Fact]
    public void The_Affix_Values_Are_The_Game_Data()
    {
        Assert.Equal(24, AnomalousOrbs.AffixId);
        Assert.Equal(128, AnomalousOrbs.Constants.SpawnTimeMin);
        Assert.Equal(148, AnomalousOrbs.Constants.SpawnTimeMax);
        Assert.Equal(3, AnomalousOrbs.Constants.NumOfOrbs);
        Assert.Equal(3, AnomalousOrbs.Constants.OrbRandomMaxDelayBetweenIndividualOrbSpawn);
        Assert.Equal(15, AnomalousOrbs.DetonateCastTime);
        Assert.Equal(0, AnomalousOrbs.DetonateInitialCooldown);
        Assert.Equal(12, AnomalousOrbs.DetonateInterruptCooldown);
        Assert.Equal(9, AnomalousOrbs.DetonateCcCooldown);
        Assert.Equal(4, AnomalousOrbs.AnomalousInstabilityIncomingDamageMultiplier);
        Assert.Equal(480, AnomalousOrbs.Constants.AnomalousResidueAdditionalGemPowerPerStack);
        Assert.Equal(3, AnomalousOrbs.Constants.AnomalousResidueMaxStacks);
        Assert.Equal(60, AnomalousOrbs.Constants.AnomalousResidueDuration);
        Assert.Equal(3727.757, AnomalousOrbGameCreature.BASE_HEALTH, 3);
        Assert.Equal(25, StormShield.AffixId);
        Assert.Equal(59, StormShield.Constants.SpawnPeriodMin);
        Assert.Equal(72, StormShield.Constants.SpawnPeriodMax);
        Assert.Equal(8, StormShield.Constants.CountdownTimer);
        Assert.Equal(0.2, StormShield.StormsFuryCritChance);
        Assert.Equal(20, StormShield.StormsFuryDuration);
    }

    [Fact]
    public void An_Orb_Is_A_Priority_Target_With_Its_Creatures_Health()
    {
        var log = Fight(Dungeon(OrbPull()), Attacks);
        var orb = log.Hits.First(h => h.Target.Name == AnomalousOrbs.OrbName).Target;
        Assert.True(orb.IsPriority);
        Assert.Equal(0, orb.SpiritPointValue);
        Assert.Equal(3727.757 * DifficultyScaling.Levels[0].Health, orb.MaxHealth, 2);
        Assert.All(log.Hits.Where(h => h.AbilityId == 1249 && h.Time is > 1 and < 29), h => Assert.Same(orb, h.Target));
        var plain = Fight(DungeonProfile.Parse($"dungeon=Test\ndifficulty=1\ntime_limit=600\n{OrbPull()}"), "actions=attack");
        Assert.DoesNotContain(plain.Hits, h => h.Target.IsPriority);
        Assert.All(plain.Hits, h => Assert.False(h.Target.IsCasting));
    }

    [Fact]
    public void An_Orb_Casts_Detonate_And_The_Party_Stops_Each_Cast()
    {
        var log = Fight(Dungeon(OrbPull()), Attacks);
        var changes = log.Casts.Where(c => c.Enemy.Name == AnomalousOrbs.OrbName).ToList();
        var stop = AnomalousOrbs.PartyFirstStopSeconds;
        var recast = (double)AnomalousOrbs.DetonateCcCooldown;
        var again = AnomalousOrbs.PartyRecastStopSeconds;
        var expected = new List<CastToggle> { new(0, true), new(stop, false) };
        for (var t = stop + recast; t < 30; t += again + recast) expected.AddRange([new CastToggle(t, true), new CastToggle(t + again, false)]);
        Assert.Equal(expected.Count, changes.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Time, changes[i].Time, 3);
            Assert.Equal(expected[i].Casting, changes[i].Casting);
        }
    }

    [Fact]
    public void The_Heros_Interrupt_Stops_A_Cast_And_The_Orb_Recasts_Twelve_Seconds_Later()
    {
        var log = Fight(Dungeon(OrbPull()), "actions=switch_target,target_if=target.is_priority\nactions+=/jawbreaker,if=target.casting\nactions+=/attack");
        Assert.NotEmpty(log.Interrupts);
        var interrupt = log.Interrupts[0];
        Assert.True(interrupt < AnomalousOrbs.PartyFirstStopSeconds);
        var begins = log.Casts.Where(c => c.Enemy.Name == AnomalousOrbs.OrbName && c.Casting).Select(c => c.Time).ToList();
        Assert.Contains(begins, t => Math.Abs(t - (interrupt + AnomalousOrbs.DetonateInterruptCooldown)) < 1e-3);
    }

    [Fact]
    public void An_Orb_Dies_At_Its_Time_And_Gives_The_Hero_A_Stack_Of_Residue()
    {
        var log = Fight(Dungeon(OrbPull(dies: 20)), Attacks);
        var orb = log.Hits.First(h => h.Target.Name == AnomalousOrbs.OrbName).Target;
        Assert.True(orb.HasDied);
        Assert.Equal(20, orb.DiesAt.TotalSeconds, 6);
        Assert.All(log.Auras.Where(a => a.Time < 20), a => Assert.Equal(0, a.Residue));
        Assert.All(log.Auras.Where(a => a.Time is > 20 and < 80), a => Assert.Equal(1, a.Residue));
        Assert.All(log.Auras.Where(a => a.Time > 80.5), a => Assert.Equal(0, a.Residue));
    }

    [Fact]
    public void An_Orb_Takes_Four_Times_The_Damage_While_It_Is_Not_Casting()
    {
        var log = Fight(Dungeon(OrbPull()), Attacks);
        var onOrb = log.Hits.Where(h => h.Target.Name == AnomalousOrbs.OrbName).ToList();
        Assert.Contains(onOrb, h => h.Casting);
        Assert.Contains(onOrb, h => !h.Casting);
        Assert.All(onOrb, h => Assert.Equal(h.Casting ? 1.0 : 4.0, h.Incoming, 9));
        Assert.All(log.Hits.Where(h => h.Target.Name != AnomalousOrbs.OrbName), h => Assert.Equal(1.0, h.Incoming, 9));
    }

    [Fact]
    public void A_Hit_Takes_The_Targets_Incoming_Multiplier_Unless_Its_Preset_Has_It_Off()
    {
        var hero = HeroImporter.Import(Build("Rime"));
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        var orb = ctx.AddEnemy(1001, 1, AnomalousOrbs.OrbName);
        var now = ctx.CurrentTime;
        var without = hero.DamageMultiplierAgainst(orb, now, incoming: false);
        orb.Auras.Apply(AnomalousOrbs.Instability, now);
        Assert.Equal(4 * without, hero.DamageMultiplierAgainst(orb, now), 9);
        Assert.Equal(without, hero.DamageMultiplierAgainst(orb, now, incoming: false), 9);
        orb.Auras.Remove(AnomalousOrbs.Instability, now);
        Assert.Equal(without, hero.DamageMultiplierAgainst(orb, now), 9);
    }

    [Fact]
    public void Residue_Over_The_Gem_Power_Cap_Raises_Max_Health_Through_Stamina()
    {
        var hero = HeroImporter.Import(Build("Gunde"));
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        var gem = hero.Gems.FirstOrDefault(g => g.Color == GemColor.Sapphire);
        var scale = hero.RelicPassives.Aggregate(1.0, (m, r) => m * r.GemPowerMultiplier);
        var basePower = gem?.BasePower ?? 0;
        var before = ctx.HeroMember.Health.Max;
        AnomalousOrbs.SetResidue(hero, GemColor.Sapphire, 1, ctx.CurrentTime);
        var overcap = Math.Max(0, basePower + 480 * scale - 1500) - Math.Max(0, basePower - 1500);
        var baseHealth = hero.Stats.BaseHealth;
        Assert.Equal(baseHealth + (before - baseHealth) * (1 + 0.00005 * overcap), ctx.HeroMember.Health.Max, 6);
        AnomalousOrbs.SetResidue(hero, GemColor.Sapphire, 0, ctx.CurrentTime);
        Assert.Equal(before, ctx.HeroMember.Health.Max, 6);
    }

    [Fact]
    public void An_Orbs_Death_Gives_A_Stack_Of_Residue_Of_Its_Colour_Up_To_Three_For_Sixty_Seconds()
    {
        var hero = HeroImporter.Import(Build("Gunde"));
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        var ruby = AnomalousOrbs.Residue[GemColor.Ruby];
        Assert.Equal(60, ruby.Duration.TotalSeconds);
        Assert.Equal(3, ruby.MaxStacks);
        var before = hero.Gems.FirstOrDefault(g => g.Color == GemColor.Ruby)?.Power ?? 0;
        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 2, ctx.CurrentTime);
        var gem = hero.Gems.First(g => g.Color == GemColor.Ruby);
        var scale = hero.RelicPassives.Aggregate(1.0, (m, r) => m * r.GemPowerMultiplier);
        Assert.Equal(gem.BasePower + 960 * scale, gem.Power, 6);
        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 0, ctx.CurrentTime);
        Assert.Equal(before == 0 ? gem.BasePower : before, gem.Power, 6);

        var many = Dungeon($"pull.1=/duration=100\npull.1+=/count=2,name=Trash Mob,hit_points=100000\npull.1+=/count=12,name={AnomalousOrbs.OrbName},dies=10");
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var log = Fight(many, "actions=attack", seed: seed);
            var after = log.Auras.Where(a => a.Time is > 10 and < 70).ToList();
            Assert.NotEmpty(after);
            Assert.All(after, a => Assert.InRange(a.ResidueMax, 1, AnomalousOrbs.Constants.AnomalousResidueMaxStacks));
            Assert.All(after, a => Assert.InRange(a.Residue, 3, 12));
            Assert.All(log.Auras.Where(a => a.Time > 70.5), a => Assert.Equal(0, a.Residue));
        }
    }

    [Fact]
    public void Orbs_Spawn_By_Rule_In_Combat_When_The_Text_Has_No_Orb()
    {
        var dungeon = Dungeon("pull.1=/duration=400\npull.1+=/count=3,name=Trash Mob,hit_points=1000000");
        var log = Fight(dungeon, Attacks);
        var orbs = log.Deaths.Where(t => t.Name == AnomalousOrbs.OrbName).ToList();
        Assert.Equal(6, orbs.Count);
        Assert.All(orbs, o => Assert.True(o.IsPriority));
        Assert.All(orbs, o => Assert.Equal(0, o.SpiritPointValue));
        var first = orbs.Min(o => o.DiesAt.TotalSeconds) - AnomalousOrbs.RuleOrbSeconds;
        Assert.InRange(first, AnomalousOrbs.Constants.SpawnTimeMin, AnomalousOrbs.Constants.SpawnTimeMax + AnomalousOrbs.Constants.OrbRandomMaxDelayBetweenIndividualOrbSpawn);
        var second = orbs.Max(o => o.DiesAt.TotalSeconds) - AnomalousOrbs.RuleOrbSeconds;
        Assert.InRange(second - first, AnomalousOrbs.Constants.SpawnTimeMin - 3, AnomalousOrbs.Constants.SpawnTimeMax + 3);

        var lined = Fight(Dungeon(OrbPull()), Attacks);
        Assert.Single(lined.Deaths, t => t.Name == AnomalousOrbs.OrbName);
    }

    [Fact]
    public void The_Spawn_Timer_Runs_In_Combat_Alone()
    {
        var dungeon = Dungeon("pull.1=/duration=100\npull.1+=/count=3,name=Trash Mob,hit_points=1000000\n" +
                              "pull.2=/duration=100,downtime=200\npull.2+=/count=3,name=Trash Mob,hit_points=1000000");
        var orbs = Fight(dungeon, Attacks).Deaths.Where(t => t.Name == AnomalousOrbs.OrbName).ToList();
        Assert.Equal(3, orbs.Count);
        Assert.All(orbs, o => Assert.InRange(o.DiesAt.TotalSeconds - AnomalousOrbs.RuleOrbSeconds, 300 + 28, 300 + 48 + 3));
    }

    [Fact]
    public void Storm_Shield_Gives_Storms_Fury_On_Its_Timer()
    {
        var dungeon = Dungeon("pull.1=/duration=300\npull.1+=/count=1,name=Trash Mob,hit_points=1000000", "storm_shield");
        var log = Fight(dungeon, "actions=attack");
        var fury = log.Auras.Where(a => a.Fury > 0).Select(a => a.Time).ToList();
        Assert.NotEmpty(fury);
        Assert.InRange(fury[0], 59 + 8, 72 + 8 + 2);
        Assert.All(log.Auras, a => Assert.InRange(a.Fury, 0, 1));
        var on = log.Auras.First(a => a.Fury > 0);
        var off = log.Auras.Last(a => a.Fury == 0 && a.Time < on.Time);
        Assert.Equal(off.CritChance + StormShield.StormsFuryCritChance, on.CritChance, 6);
        var dungeonWithout = DungeonProfile.Parse("dungeon=Test\ndifficulty=1\ntime_limit=600\npull.1=/duration=300\npull.1+=/count=1,name=Trash Mob,hit_points=1000000");
        Assert.All(Fight(dungeonWithout, "actions=attack").Auras, a => Assert.Equal(0, a.Fury));
    }

    [Fact]
    public void A_New_Storms_Fury_Refreshes_The_One_Stack()
    {
        var hero = HeroImporter.Import(Build("Gunde"));
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        hero.Auras.Apply(StormShield.StormsFury, SimTime.FromSeconds(0));
        Assert.Equal(20, hero.Auras.Get(StormShield.StormsFury, SimTime.FromSeconds(0))!.ExpiresAt.TotalSeconds, 0.05);
        hero.Auras.Apply(StormShield.StormsFury, SimTime.FromSeconds(12));
        var fury = hero.Auras.Get(StormShield.StormsFury, SimTime.FromSeconds(12))!;
        Assert.Equal(1, fury.Stacks);
        Assert.Equal(32, fury.ExpiresAt.TotalSeconds, 0.05);
    }

    [Fact]
    public void Exsanguinate_Takes_None_Of_An_Orbs_Four_Times()
    {
        var exsanguinated = new List<ExsanguinateDamage>();
        var hits = new List<ExsanguinateHit>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(Build("Gunde"));
            hero.GetAbility<FellowshipSim.Core.Heroes.Gunde.Abilities.HeartSplitter>()!.Exsanguinated += (_, target, damage, _) => exsanguinated.Add(new ExsanguinateDamage(damage, target));
            hero.OnDamageDealt += (in DamageContext hit) =>
            {
                if (hit.AbilityId == LogIds.Effect(FellowshipSim.Core.Heroes.Gunde.Abilities.HeartSplitter.ExsanguinateEffectId) && hit.Target is { } enemy)
                    hits.Add(new ExsanguinateHit(hit.Amount, enemy, enemy.Auras.Fold(StatType.IncomingDamageMultiplier, 1.0, hit.Timestamp)));
            };
            return hero;
        }, AplParser.ParseScript("actions=switch_target,target_if=target.is_priority\nactions+=/heart_splitter\nactions+=/grim_carve\nactions+=/blood_arc\nactions+=/attack"));
        simulator.Run(SimTime.FromSeconds(600), iterations: 1, seeds: FightSeeds.Of(1), degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: Dungeon(OrbPull(dies: 50))));
        var onOrb = hits.Where(h => h.Target.Name == AnomalousOrbs.OrbName && h.Incoming == 4.0).ToList();
        Assert.NotEmpty(onOrb);
        Assert.All(onOrb, h => Assert.Contains(exsanguinated, e => ReferenceEquals(e.Target, h.Target) && h.Amount / e.Damage is > 0.8 and < 1.25));
    }

    [Fact]
    public void A_Charge_Due_In_A_Boss_Fight_Waits_For_The_Bosss_Window_And_A_Bosss_End_Drops_It()
    {
        const double BossWindowWait = 12.4;
        var boss = Dungeon("pull.1=/duration=300,final=1\npull.1+=/boss.1,name=Boss,hit_points=1000000", "storm_shield");
        var first = Fight(boss, "actions=attack").Auras.First(a => a.Fury > 0).Time;
        Assert.InRange(first, 59 + BossWindowWait + 8, 72 + BossWindowWait + 8 + 2);

        var ends = Dungeon("pull.1=/duration=70\npull.1+=/boss.1,name=Boss,hit_points=1000000\n" +
                           "pull.2=/duration=300,chain_with=1\npull.2+=/count=1,name=Trash Mob,hit_points=1000000", "storm_shield");
        foreach (var seed in new[] { 1, 2, 3, 4 })
        {
            var next = Fight(ends, "actions=attack", seed: seed).Auras.First(a => a.Fury > 0).Time;
            Assert.True(next is >= 70 + 8 and <= 72 + 8 + 1 or >= 70 + 59 + 8 and <= 70 + 72 + 8 + 1, $"Storm's Fury at {next} s");
        }
    }

    private static CastsResult Casts(DungeonProfile dungeon, int iterations)
    {
        var casts = new List<AbilityCast>();
        Hero? made = null;
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(Build("Gunde"));
            made = hero;
            var fight = 0;
            var last = 0.0;
            hero.OnCastCompleted += (ability, _, now) =>
            {
                if (now.TotalSeconds < last) fight++;
                last = now.TotalSeconds;
                if (ability.Cooldown <= SimTime.Zero || ability.CooldownScalesWithHaste) return;
                casts.Add(new AbilityCast(fight, ability.Name, hero.Stats.CooldownReductionPct, (hero.CooldownOf(ability).NextChargeAt - now).TotalSeconds));
            };
            return hero;
        }, AplParser.ParseScript("actions=heart_splitter\nactions+=/grim_carve\nactions+=/blood_arc\nactions+=/attack"));
        simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations: iterations, seeds: FightSeeds.Of(1), degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon));
        return new CastsResult(casts, made!);
    }

    [Fact]
    public void Ultimatum_Adds_Its_Cooldown_Reduction_In_Each_Fight_And_Takes_It_Away_After()
    {
        Assert.Equal(16, DungeonAffix.ByKey("ultimatum")!.Id);
        Assert.Equal(["ultimatum"], Dungeon("pull.1=/duration=30,count=1,name=Imp,hit_points=900", "ultimatum").Affixes);
        const string Pull = "pull.1=/duration=60\npull.1+=/count=1,name=Trash Mob,hit_points=1000000";
        var baseline = HeroImporter.Import(Build("Gunde")).Stats.CooldownReductionPct;

        var (plain, _) = Casts(DungeonProfile.Parse($"dungeon=Test\ndifficulty=1\ntime_limit=600\n{Pull}"), 1);
        var (casts, hero) = Casts(Dungeon(Pull, "ultimatum"), 2);
        Assert.Equal(baseline, hero.Stats.CooldownReductionPct);
        Assert.Equal([0, 1], casts.Select(c => c.Fight).Distinct());
        Assert.All(casts, c => Assert.Equal(baseline + 0.10, c.Reduction));
        Dictionary<string, double> First(IEnumerable<AbilityCast> fight) =>
            fight.GroupBy(c => c.Ability).ToDictionary(g => g.Key, g => g.First().Cooldown);
        var without = First(plain);
        foreach (var fight in new[] { 0, 1 })
        {
            var with = First(casts.Where(c => c.Fight == fight));
            Assert.NotEmpty(with);
            Assert.All(with, c => Assert.True(c.Value < without[c.Key], $"{c.Key}: {c.Value} s with Ultimatum, {without[c.Key]} s without"));
        }
    }

    [Fact]
    public void A_Replay_Of_An_Ultimatum_Run_Has_Its_Cooldown_Reduction_Once()
    {
        var character = Build("Gunde");
        var script = new ReplayScript
        {
            Schema = ReplayScript.SchemaVersion,
            ReportCode = "test",
            FightId = 1,
            FightName = "Test",
            DurationSeconds = 10,
            DungeonModifierIds = [16],
            Player = new ReplayPlayer { Id = 1, Name = "Tester", Hero = character.Hero },
            Character = character,
            Commands = [new ReplayCommand { Time = 0.5, Kind = CommandKind.EnemyArise, Enemy = new UnitRef(100, 1), Name = "Dummy", MaxHp = 1e9, Hp = 1e9 }],
        };
        var baseline = HeroImporter.Import(character).Stats.CooldownReductionPct;
        var hero = ReplayDriver.CreateHero(script);
        Assert.Equal(baseline + 0.10, hero.Stats.CooldownReductionPct);
        new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        Assert.Equal(baseline + 0.10, hero.Stats.CooldownReductionPct);
    }

    [Fact]
    public void Greater_Warpstones_Values_Are_The_Game_Data_Of_Affix_35_And_Effect_3370()
    {
        var affix = Assert.IsType<GreaterWarpstones>(DungeonAffix.ById(35));
        Assert.Equal("greater_warpstones", affix.Key);
        Assert.Contains("cooldown of abilities by 10%", affix.Description);
        Assert.Contains("the Spirit ability by 25%", affix.Description);
        Assert.Contains("a Warpstone for 90 seconds.", affix.Description);
        Assert.Equal(1_003_370, GreaterWarpstones.WarpingBurden.LogId);
        Assert.Equal(0.9, GreaterWarpstones.WarpingBurdenCooldownRecovery);
        Assert.Equal(0.75, GreaterWarpstones.WarpingBurdenSpiritGenerationDamage);
        Assert.Equal(1.25, GreaterWarpstones.WarpingBurdenSpiritRegenPeriod);
        Assert.True(GreaterWarpstones.WarpingBurden.KeepsOnDeath);
    }

    private static RimeFightLog RimeFights(string affixLine)
    {
        var iceBlitz = new List<IceBlitzCast>();
        var spirit = new List<SpiritGain>();
        var dungeon = DungeonProfile.Parse($"dungeon=Test\ndifficulty=1\ntime_limit=40\n{affixLine}pull.1=/duration=40,count=1,name=Trash Mob,hit_points=1000000");
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(Build("Rime"));
            var fight = -1;
            hero.FightBegun += _ => fight++;
            hero.OnCastCompleted += (ability, _, now) =>
            {
                if (ability is IceBlitz) iceBlitz.Add(new IceBlitzCast(fight, hero.CooldownRate(ability, now), (hero.CooldownOf(ability).NextChargeAt - now).TotalSeconds));
            };
            hero.OnResourceGained += (resource, amount, _, ctx) =>
            {
                if (resource == Hero.SpiritPoints) spirit.Add(new SpiritGain(fight, ctx.CurrentTime.TotalSeconds, amount));
            };
            return hero;
        }, AplParser.ParseScript("actions=ice_blitz\nactions+=/frost_bolt"));
        simulator.Run(SimTime.FromSeconds(40), iterations: 2, seeds: FightSeeds.Of(1), degreeOfParallelism: 1, fight: new FightOptions(Dungeon: dungeon));
        return new RimeFightLog(iceBlitz, spirit);
    }

    [Fact]
    public void Greater_Warpstones_Takes_0_1_Off_The_Cooldown_Rate_In_Each_Fight()
    {
        var plain = RimeFights("").IceBlitz.First();
        var casts = RimeFights("affixes=greater_warpstones\n").IceBlitz;
        Assert.Equal([0, 1], casts.Select(c => c.Fight).Distinct());
        Assert.All(casts, c => Assert.Equal(plain.Rate - 0.1, c.Rate, 9));
        Assert.All(casts, c => Assert.Equal(plain.Seconds * plain.Rate / c.Rate, c.Seconds, 2));
        Assert.All(casts, c => Assert.True(c.Seconds > plain.Seconds));
    }

    [Fact]
    public void Greater_Warpstones_Spirit_Regenerates_Each_3_75_Seconds_From_The_Start_Of_Each_Fight()
    {
        List<double> Times(string affixLine, int fight) =>
            RimeFights(affixLine).Spirit.Where(s => s.Fight == fight && s.Amount == 1.0).Select(s => Math.Round(s.Time, 6)).ToList();
        foreach (var fight in new[] { 0, 1 })
        {
            Assert.Equal([3.0, 6.0, 9.0, 12.0], Times("", fight).Take(4));
            Assert.Equal([3.75, 7.5, 11.25, 15.0], Times("affixes=greater_warpstones\n", fight).Take(4));
        }
    }

    [Fact]
    public void Greater_Warpstones_Spirit_From_Damage_Is_0_75_Of_It()
    {
        double Gained(bool warpstones)
        {
            var hero = HeroImporter.Import(Build("Rime"));
            if (warpstones) DungeonAffix.ById(35)!.ApplyToHero(hero);
            hero.ResetForIteration();
            var ctx = new SimulationContext(hero);
            var enemy = ctx.AddEnemy(100, 1, "Dummy", maxHealth: 1000);
            enemy.SpiritPointValue = 40;
            var gained = 0.0;
            hero.OnResourceGained += (resource, amount, _, _) => gained += resource == Hero.SpiritPoints ? amount : 0;
            hero.EarnSpiritPoints(enemy, 0.5, ctx);
            return gained;
        }
        Assert.Equal(40 * 0.5 * 0.25, Gained(warpstones: false), 9);
        Assert.Equal(40 * 0.5 * 0.25 * 0.75, Gained(warpstones: true), 9);
    }

    [Fact]
    public void A_Replay_Of_A_Greater_Warpstones_Run_Has_Warping_Burden_Once()
    {
        var character = Build("Rime");
        var script = new ReplayScript
        {
            Schema = ReplayScript.SchemaVersion,
            ReportCode = "test",
            FightId = 1,
            FightName = "Test",
            DurationSeconds = 10,
            DungeonModifierIds = [35],
            Player = new ReplayPlayer { Id = 1, Name = "Tester", Hero = character.Hero },
            Character = character,
            Commands = [new ReplayCommand { Time = 0.5, Kind = CommandKind.EnemyArise, Enemy = new UnitRef(100, 1), Name = "Dummy", MaxHp = 1e9, Hp = 1e9 }],
        };
        var baseline = HeroImporter.Import(character).PassiveAuras.SelectMany(a => a.Modifiers).Where(m => m.Type == StatType.CooldownRecovery).Sum(m => m.Value - 1.0);
        var hero = ReplayDriver.CreateHero(script);
        var spirit = new List<double>();
        hero.OnResourceGained += (resource, _, _, ctx) =>
        {
            if (resource == Hero.SpiritPoints) spirit.Add(Math.Round(ctx.CurrentTime.TotalSeconds, 6));
        };
        new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        Assert.Single(hero.PassiveAuras, GreaterWarpstones.WarpingBurden);
        Assert.Equal(1, hero.Auras.GetStacks(GreaterWarpstones.WarpingBurden, SimTime.Zero));
        Assert.Equal(baseline - 0.1, hero.Auras.SumBonuses(StatType.CooldownRecovery, SimTime.Zero), 9);
        Assert.Equal([3.75, 7.5], spirit.Take(2));
    }

    [Fact]
    public void A_Dungeon_With_The_Affixes_Of_No_Effect_On_The_Hero_Has_The_Result_Of_The_Dungeon_Without_Them()
    {
        string Json(string affixLine)
        {
            var dungeon = DungeonProfile.Parse($"dungeon=Test\ndifficulty=24\ntime_limit=300\n{affixLine}pull.1=/duration=290\npull.1+=/count=2,name=Trash Mob,hit_points=100000000\n"
                + "pull.2=/duration=60,downtime=5\npull.2+=/boss.1,name=Big Boss,hit_points=500000000");
            var simulator = new MonteCarloSimulator(() => HeroImporter.Import(Build("Gunde")), AplParser.ParseScript("actions=attack"));
            return JsonSerializer.Serialize(simulator.Run(SimTime.FromSeconds(300), 10, seeds: FightSeeds.Of(1), degreeOfParallelism: 1,
                fight: new FightOptions(Dungeon: dungeon)));
        }
        Assert.Equal(Json(""), Json("affixes=vayrs_legacy,ashas_regret,blood_shards,challenge,binding_ice,empowered_minions,meteor_rain,stone_skin,"
            + "shadow_lords_trial,ghorn_the_avalanche,eira_the_white_witch\n"));
    }
}