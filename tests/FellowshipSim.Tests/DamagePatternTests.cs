using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// A training fight's damage pattern (<see cref="DamagePattern"/>): a healer's three kinds of hit on the party, and a tank's
/// three kinds on the hero.
/// </summary>
public class DamagePatternTests(ITestOutputHelper output)
{
    /// <summary>
    /// A hero of <paramref name="record"/> with no stats but its Stamina and Armor, no talents and no gear: Wait does
    /// nothing, and Test Heal heals one living member <see cref="HealShare"/> of its max health.
    /// </summary>
    private sealed class PatternHero(GameHeroRecord record) : Hero
    {
        private readonly GameHeroRecord _record = record;

        public override MainStat MainStat => MainStat.Strength;

        public override GameHeroRecord Record => _record;

        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];

        public double HealShare { get; init; }

        public static PatternHero Create(GameHeroRecord record, double healShare = 0)
        {
            var hero = new PatternHero(record) { HealShare = healShare };
            hero.Initialize();
            // The pattern's hits take the record's formula alone: a tank record's passive is off.
            hero.FightBegun += _ => hero.Auras.Remove(TankReducedIncomingDamage.Aura, SimTime.Zero);
            return hero;
        }

        public override void Initialize()
        {
            Abilities.Add(new PatternAbility(this, 1, "Wait", AbilityTargetKind.Enemy, (_, _) => { }));
            Abilities.Add(new PatternAbility(this, 2, "Test Heal", AbilityTargetKind.LivingMember,
                (ctx, ability) => ability.HealHealthShare(ctx, ability.TargetMember(ctx), HealShare)));
        }

        public override void ResetForIteration() => ResetCombatState();
    }

    /// <summary>An instant ability of a 1 s cooldown whose cast does <paramref name="effect"/>.</summary>
    private sealed class PatternAbility : Ability
    {
        private readonly Action<SimulationContext, PatternAbility> _effect;

        public PatternAbility(Hero owner, int id, string name, AbilityTargetKind kind, Action<SimulationContext, PatternAbility> effect)
            : base(owner, id, name)
        {
            _effect = effect;
            TargetKind = kind;
            SetCooldown(1);
        }

        public PartyMember TargetMember(SimulationContext ctx) => CastTargetMember(ctx);

        public override void Execute(SimulationContext ctx, EnemyTarget target)
        {
            TriggerCooldown(ctx);
            _effect(ctx, this);
        }
    }

    private static readonly GameHeroRecord Vigour = GameHeroData.ByName("Vigour")!;

    /// <summary>Helena's record with dodge, parry and block chance 0.</summary>
    private static readonly GameHeroRecord Unavoiding = GameHeroData.ByName("Helena")! with { DodgeChance = 0, ParryChance = 0, BlockChance = 0 };

    /// <summary>The standard party of a healer hero: a Helena tank and two DPS heroes.</summary>
    private static readonly PartyMemberSpec[] StandardParty =
    [
        new("Tanky", Role.Tank, "Helena", 600, 700),
        new("Archer", Role.Dps, "Elarion", 450, 300),
        new("Blades", Role.Dps, "Mara", 450, 300),
    ];

    /// <summary>One hit of the pattern: the fight, its time, the member, the hit's raw amount and the member's max health, and the result.</summary>
    private sealed record Taken(int Fight, double At, PartyMember Member, string Name, double Raw, double Max, DamageTaken Result);

    /// <summary>
    /// <paramref name="fights"/> fights of <paramref name="seconds"/> of <paramref name="pattern"/> on a hero of
    /// <paramref name="record"/> and <paramref name="party"/>, against one training dummy: a healer's pattern for a healer
    /// record, a tank's for a tank record at <paramref name="difficulty"/>. <paramref name="setup"/> runs at each fight's start.
    /// </summary>
    private static List<Taken> Fights(DamagePattern pattern, int fights, double seconds, GameHeroRecord record, IReadOnlyList<PartyMemberSpec> party,
        int difficulty = 47, bool deaths = false, Action<SimulationContext>? setup = null)
    {
        var taken = new List<Taken>();
        for (int fight = 1; fight <= fights; fight++)
        {
            var hero = PatternHero.Create(record);
            hero.Stats.Stamina = 500;
            hero.Stats.Armor = 700;
            var ctx = new SimulationContext(hero) { Deaths = deaths };
            ctx.SeedRolls(fight);
            hero.ResetForIteration();
            hero.BeginFight(ctx);
            ctx.MakeParty(party);
            ctx.FightEnd = SimTime.FromSeconds(seconds);
            var dummy = ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 100_000_000);
            // MonteCarloSimulator.Fight's training dummies are so.
            dummy.IsTrainingDummy = true;
            ctx.Player.CurrentTarget = dummy;
            int f = fight;
            foreach (var member in ctx.Party)
            {
                member.DamageTaken += (m, result, hit, c) => taken.Add(new Taken(f, c.CurrentTime.TotalSeconds, m, hit.AbilityName, hit.Amount, m.Health.Max, result));
            }
            setup?.Invoke(ctx);
            if (record.Role == Role.Healer) DamagePatternHits.BeginHealer(ctx, pattern, dummy);
            else DamagePatternHits.BeginTank(ctx, pattern, dummy, DifficultyScaling.WithDifficulty(difficulty)!);
            ctx.RunUntil(SimTime.FromSeconds(seconds), null);
        }
        return taken;
    }

    private static readonly DamagePattern NoSpread = DamagePattern.Default with { Spread = 0, IntervalSpread = 0 };

    // The hits each fight of a renewal process with a first hit one interval in: L / I - 1/2, the spread's own term
    // (variance / (2 I²), 0.0017 at a spread of 0.2) aside.
    private static double HitsAFight(double seconds, double interval) => seconds / interval - 0.5;

    // ------------------------------------------------------------------ a healer's pattern

    [Fact]
    public void A_Healers_Three_Kinds_Hit_At_Their_Rates_And_Mean_Shares_Over_1000_Fights()
    {
        const int fights = 1000;
        const double seconds = 300;
        var taken = Fights(DamagePattern.Default, fights, seconds, Vigour, StandardParty);
        var p = DamagePattern.Default;

        var tank = taken.Where(t => t.Name == DamagePattern.TankHitName).ToList();
        var pulse = taken.Where(t => t.Name == DamagePattern.PartyPulseName).ToList();
        var single = taken.Where(t => t.Name == DamagePattern.MemberHitName).ToList();
        output.WriteLine($"tank_hit {tank.Count / (fights * seconds / 60):F3} a minute, mean share {tank.Average(t => t.Raw / t.Max):F5}");
        output.WriteLine($"party_pulse {pulse.Count / 4.0 / (fights * seconds / 60):F3} a minute, mean share {pulse.Average(t => t.Raw / t.Max):F5}");
        output.WriteLine($"member_hit {single.Count / (fights * seconds / 60):F3} a minute, mean share {single.Average(t => t.Raw / t.Max):F5}");

        // Hits a minute: 60 / interval, less the half hit a fight the first interval leaves out.
        Assert.InRange(tank.Count / (double)fights, HitsAFight(seconds, 1.670) * 0.995, HitsAFight(seconds, 1.670) * 1.005);
        Assert.InRange(pulse.Count / 4.0 / fights, HitsAFight(seconds, 7.729) * 0.995, HitsAFight(seconds, 7.729) * 1.005);
        Assert.InRange(single.Count / (double)fights, HitsAFight(seconds, 7.563) * 0.995, HitsAFight(seconds, 7.563) * 1.005);
        // Mean shares: the spread's mean is 1.
        Assert.Equal(0.08430, tank.Average(t => t.Raw / t.Max), 3);
        Assert.Equal(0.16616, pulse.Average(t => t.Raw / t.Max), 3);
        Assert.Equal(0.25253, single.Average(t => t.Raw / t.Max), 3);
        Assert.Equal((p.TankHit, p.TankHitInterval, p.PartyPulse, p.PartyPulseInterval, p.MemberHit, p.MemberHitInterval),
            (0.08430, 1.670, 0.16616, 7.729, 0.25253, 7.563));

        // tank_hit on the tank alone; a pulse on all four members at once; member_hit on each of the three others in a third.
        Assert.All(tank, t => Assert.Equal("Tanky", t.Member.Spec.Name));
        Assert.All(pulse.GroupBy(t => (t.Fight, t.At)), g => Assert.Equal(4, g.Select(t => t.Member).Distinct().Count()));
        Assert.DoesNotContain(single, t => t.Member.Spec.Role == Role.Tank);
        foreach (var member in single.GroupBy(t => t.Member.Spec.Name)) Assert.InRange(member.Count() / (double)single.Count, 0.32, 0.347);
        Assert.Equal(3, single.Select(t => t.Member.Spec.Name).Distinct().Count());
        // A hit of no flag: no outcome but a hit, and every term 1 for these members.
        Assert.All(taken, t => Assert.Equal(IncomingHitOutcome.Hit, t.Result.Outcome));
        Assert.All(taken, t => Assert.Equal(t.Raw, t.Result.Amount, 6));
    }

    [Fact]
    public void A_Kinds_First_Hit_Is_One_Interval_After_The_Fights_Start()
    {
        var exact = Fights(NoSpread, 1, 30, Vigour, StandardParty);
        Assert.Equal(1.670, exact.First(t => t.Name == DamagePattern.TankHitName).At, 6);
        Assert.Equal(7.729, exact.First(t => t.Name == DamagePattern.PartyPulseName).At, 6);
        Assert.Equal(7.563, exact.First(t => t.Name == DamagePattern.MemberHitName).At, 6);
        Assert.Equal([1.67, 3.34, 5.01], exact.Where(t => t.Name == DamagePattern.TankHitName).Take(3).Select(t => Math.Round(t.At, 6)));

        var spread = Fights(DamagePattern.Default, 1000, 10, Vigour, StandardParty);
        var first = spread.Where(t => t.Name == DamagePattern.TankHitName).GroupBy(t => t.Fight).Select(g => g.Min(t => t.At)).ToList();
        Assert.Equal(1000, first.Count);
        // SimTime has whole milliseconds.
        Assert.InRange(first.Min(), 1.670 * 0.9 - 0.001, 1.670 * 0.905);
        Assert.InRange(first.Max(), 1.670 * 1.095, 1.670 * 1.1 + 0.001);
    }

    [Fact]
    public void Each_Hit_And_Each_Interval_Spread_From_0_9_To_1_1_At_0_2_And_Not_At_0()
    {
        var taken = Fights(DamagePattern.Default, 300, 60, Vigour, StandardParty);
        var tank = taken.Where(t => t.Name == DamagePattern.TankHitName).ToList();
        var shares = tank.Select(t => t.Raw / t.Max / 0.08430).ToList();
        var gaps = tank.GroupBy(t => t.Fight).SelectMany(g => g.Zip(g.Skip(1), (a, b) => (b.At - a.At) / 1.670)).ToList();
        output.WriteLine($"hit spread {shares.Min():F4} to {shares.Max():F4}; interval spread {gaps.Min():F4} to {gaps.Max():F4}");
        Assert.InRange(shares.Min(), 0.9, 0.905);
        Assert.InRange(shares.Max(), 1.095, 1.1);
        // SimTime has whole milliseconds.
        Assert.InRange(gaps.Min(), 0.9 - 0.002 / 1.670, 0.905);
        Assert.InRange(gaps.Max(), 1.095, 1.1 + 0.002 / 1.670);

        var exact = Fights(NoSpread, 20, 60, Vigour, StandardParty).Where(t => t.Name == DamagePattern.TankHitName).ToList();
        Assert.All(exact, t => Assert.Equal(0.08430, t.Raw / t.Max, 9));
    }

    [Fact]
    public void A_Kind_With_A_Share_Of_0_Has_No_Hit()
    {
        var taken = Fights(DamagePattern.Default with { PartyPulse = 0 }, 20, 60, Vigour, StandardParty);
        Assert.DoesNotContain(taken, t => t.Name == DamagePattern.PartyPulseName);
        Assert.Contains(taken, t => t.Name == DamagePattern.TankHitName);
        Assert.Contains(taken, t => t.Name == DamagePattern.MemberHitName);
        Assert.Empty(Fights(DamagePattern.Default with { Scale = 0 }, 5, 60, Vigour, StandardParty));
    }

    [Fact]
    public void Damage_Scale_Multiplies_Each_Amount()
    {
        var one = Fights(DamagePattern.Default, 20, 60, Vigour, StandardParty);
        var two = Fights(DamagePattern.Default with { Scale = 2 }, 20, 60, Vigour, StandardParty);
        Assert.Equal(one.Count, two.Count);
        Assert.Equal(one.Select(t => (t.Fight, t.At, t.Name)), two.Select(t => (t.Fight, t.At, t.Name)));
        Assert.All(one.Zip(two), p => Assert.Equal(2 * p.First.Raw, p.Second.Raw, 6));

        var half = Fights(DamagePattern.Default with { Scale = 0.5 }, 20, 60, Unavoiding, []);
        var tankOne = Fights(DamagePattern.Default, 20, 60, Unavoiding, []);
        Assert.All(tankOne.Zip(half), p => Assert.Equal(0.5 * p.First.Raw, p.Second.Raw, 6));
    }

    [Fact]
    public void The_Heros_Absorb_And_Damage_Reduction_Aura_On_A_Member_Act_On_A_Hit()
    {
        var reduction = AuraDef.Effect("Test Guard", 9901, 60, 1, StatModifier.More(StatType.IncomingDamageMultiplier, 0.5));
        var taken = Fights(NoSpread with { PartyPulse = 0, MemberHit = 0 }, 1, 4, Vigour, StandardParty, setup: ctx =>
        {
            var tank = ctx.Party.Single(m => m.Spec.Name == "Tanky");
            ctx.ApplyAbsorb(tank, ctx.Player, 77, 1000, 60, 1.0);
            // The aura from the hit before the second.
            ctx.Schedule(SimTime.FromSeconds(2), c => tank.Actor.Auras.Apply(reduction, c.CurrentTime));
        });
        Assert.Equal(2, taken.Count);
        double raw = 0.08430 * taken[0].Max;
        Assert.Equal(raw, taken[0].Raw, 6);
        Assert.Equal(1000, taken[0].Result.Absorbed, 6);
        Assert.Equal(raw - 1000, taken[0].Result.Amount, 6);
        Assert.Equal(0, taken[1].Result.Absorbed, 6);
        Assert.Equal(raw * 0.5, taken[1].Result.Amount, 6);
    }

    [Fact]
    public void A_Member_At_0_Health_Dies_And_Its_Kind_Hits_No_Other()
    {
        var taken = Fights(NoSpread with { TankHit = 0.6, PartyPulse = 0, MemberHit = 0 }, 1, 20, Vigour, StandardParty, deaths: true);
        Assert.Equal(2, taken.Count);
        Assert.All(taken, t => Assert.Equal("Tanky", t.Member.Spec.Name));
        Assert.True(taken[1].Member.Health.IsDead);
        Assert.Equal(2 * 1.670, taken[1].At, 6);
    }

    [Fact]
    public void A_Party_With_No_Tank_Has_No_Tank_Hit_And_One_With_Two_Hits_The_First()
    {
        var noTank = Fights(DamagePattern.Default, 20, 60, Vigour, [new("Archer", Role.Dps, "Elarion", 450, 300), new("Blades", Role.Dps, "Mara", 450, 300)]);
        Assert.DoesNotContain(noTank, t => t.Name == DamagePattern.TankHitName);
        Assert.Equal(3, noTank.Where(t => t.Name == DamagePattern.MemberHitName).Select(t => t.Member.Spec.Name).Distinct().Count());

        var twoTanks = Fights(DamagePattern.Default, 20, 60, Vigour, [new("Tanky", Role.Tank, "Helena", 600, 700), new("Shield", Role.Tank, "Xavian", 600, 700), new("Archer", Role.Dps, "Elarion", 450, 300)]);
        Assert.All(twoTanks.Where(t => t.Name == DamagePattern.TankHitName), t => Assert.Equal("Tanky", t.Member.Spec.Name));
        Assert.All(twoTanks.Where(t => t.Name == DamagePattern.MemberHitName), t => Assert.NotEqual(Role.Tank, t.Member.Spec.Role));
        Assert.Equal(4, twoTanks.Where(t => t.Name == DamagePattern.PartyPulseName).Select(t => t.Member.Spec.Name).Distinct().Count());
    }

    // ------------------------------------------------------------------ a tank's pattern

    [Fact]
    public void A_Tanks_Three_Kinds_Hit_At_Their_Rates_And_Mean_Amounts_Over_1000_Fights()
    {
        const int fights = 1000;
        const double seconds = 300;
        var taken = Fights(DamagePattern.Default, fights, seconds, Unavoiding, []);
        var p = DamagePattern.Default;
        Assert.Equal((p.AutoAttack, p.AutoAttackInterval, p.PhysicalHit, p.PhysicalHitInterval, p.MagicHit, p.MagicHitInterval),
            (174.360, 0.888, 341.026, 9.624, 116.892, 2.569));
        Assert.Equal(175.45, DifficultyScaling.WithDifficulty(47)!.Damage);
        foreach (var (name, amount, interval) in new[] { ("auto_attack", 174.360, 0.888), ("physical_hit", 341.026, 9.624), ("magic_hit", 116.892, 2.569) })
        {
            var hits = taken.Where(t => t.Name == name).ToList();
            output.WriteLine($"{name}: {hits.Count / (fights * seconds / 60):F3} a minute, mean raw {hits.Average(t => t.Raw):F1}, mean unmitigated {hits.Average(t => t.Result.Unmitigated):F1}");
            Assert.InRange(hits.Count / (double)fights, HitsAFight(seconds, interval) * 0.995, HitsAFight(seconds, interval) * 1.005);
            Assert.InRange(hits.Average(t => t.Raw), amount * 175.45 * 0.998, amount * 175.45 * 1.002);
            // Unmitigated is the raw amount on a hit, 0 on a miss: an auto attack misses 0.05 of the time.
            double hitShare = name == "auto_attack" ? 1 - DamageTakenFormula.MissChance : 1;
            Assert.InRange(hits.Average(t => t.Result.Unmitigated), amount * 175.45 * hitShare * 0.99, amount * 175.45 * hitShare * 1.01);
        }
        Assert.All(taken, t => Assert.True(t.Member.IsHero));
    }

    [Theory]
    [InlineData(35, 80.57)]
    [InlineData(47, 175.45)]
    public void A_Tanks_Base_Amount_Is_Times_The_Difficultys_Damage_Scale(int difficulty, double scale)
    {
        var taken = Fights(NoSpread, 1, 30, Unavoiding, [], difficulty);
        Assert.Equal(174.360 * scale, taken.First(t => t.Name == DamagePattern.AutoAttackName).Raw, 6);
        Assert.Equal(341.026 * scale, taken.First(t => t.Name == DamagePattern.PhysicalHitName).Raw, 6);
        Assert.Equal(116.892 * scale, taken.First(t => t.Name == DamagePattern.MagicHitName).Raw, 6);
    }

    [Fact]
    public void An_Auto_Attack_Is_Dodged_Parried_And_Blocked_And_The_Other_Kinds_Are_Not()
    {
        var avoiding = Unavoiding with { DodgeChance = 0.1, ParryChance = 0.1, BlockChance = 0.1 };
        var taken = Fights(DamagePattern.Default, 200, 300, avoiding, []);
        var auto = taken.Where(t => t.Name == DamagePattern.AutoAttackName).ToList();
        double Share(IncomingHitOutcome outcome) => auto.Count(t => t.Result.Outcome == outcome) / (double)auto.Count;
        output.WriteLine($"{auto.Count} auto attacks: miss {Share(IncomingHitOutcome.Miss):F4}, dodge {Share(IncomingHitOutcome.Dodge):F4}, parry {Share(IncomingHitOutcome.Parry):F4}, block {Share(IncomingHitOutcome.Block):F4}");
        Assert.InRange(Share(IncomingHitOutcome.Miss), 0.045, 0.055);
        Assert.InRange(Share(IncomingHitOutcome.Dodge), 0.095, 0.105);
        Assert.InRange(Share(IncomingHitOutcome.Parry), 0.095, 0.105);
        Assert.InRange(Share(IncomingHitOutcome.Block), 0.095, 0.105);
        // A blocked hit: amount × 0.8 − Armor × 0.15, after the armor term.
        var blocked = auto.First(t => t.Result.Outcome == IncomingHitOutcome.Block);
        Assert.Equal(DamageTakenFormula.Blocked(blocked.Raw * DamageTakenFormula.ArmorMultiplier(700), DamageTakenFormula.BlockDamageReductionMultiplier, 700), blocked.Result.Amount, 6);
        Assert.All(taken.Where(t => t.Name != DamagePattern.AutoAttackName), t => Assert.Equal(IncomingHitOutcome.Hit, t.Result.Outcome));
    }

    [Fact]
    public void Armor_Acts_On_A_Physical_Hit_And_Not_On_A_Magic_Hit()
    {
        var taken = Fights(NoSpread, 1, 30, Unavoiding, []);
        var physical = taken.First(t => t.Name == DamagePattern.PhysicalHitName);
        var magic = taken.First(t => t.Name == DamagePattern.MagicHitName);
        Assert.Equal(physical.Raw * DamageTakenFormula.ArmorMultiplier(700), physical.Result.Amount, 6);
        Assert.Equal(magic.Raw, magic.Result.Amount, 6);
        Assert.True(DamageTakenFormula.ArmorMultiplier(700) < 0.8);
    }

    [Fact]
    public void The_Heros_Aura_On_The_First_Dummy_Scales_A_Hit()
    {
        var weakened = AuraDef.Effect("Test Weakness", 9902, 60, 1, StatModifier.More(StatType.DamageScale, 0.5));
        var plain = Fights(NoSpread, 1, 30, Unavoiding, []);
        var scaled = Fights(NoSpread, 1, 30, Unavoiding, [], setup: ctx => ctx.AllEnemies[0].Auras.Apply(weakened, SimTime.Zero));
        Assert.Equal(plain.Count, scaled.Count);
        Assert.All(plain.Zip(scaled), p => Assert.Equal(0.5 * p.First.Raw, p.Second.Raw, 6));
    }

    // ------------------------------------------------------------------ through the simulator

    private static MonteCarloResult Sim(GameHeroRecord record, FightOptions options, int fights, double seconds, int targets = 1,
        double healShare = 0, List<(double At, string Name, double Raw)>? hits = null)
    {
        string apl = healShare > 0 ? "actions=test_heal,target_if=min:member.health.pct\nactions+=/wait" : "actions=wait";
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = PatternHero.Create(record, healShare);
            hero.Stats.Stamina = 500;
            hero.Stats.Armor = 700;
            if (hits != null) hero.OnDamageTaken += (_, hit, ctx) => hits.Add((ctx.CurrentTime.TotalSeconds, hit.AbilityName, hit.Amount));
            return hero;
        }, AplParser.ParseScript(apl));
        return sim.Run(SimTime.FromSeconds(seconds), fights, targets, degreeOfParallelism: 1, fight: options);
    }

    private static FightOptions Training(DamagePattern? pattern = null, bool enemyPattern = false, IReadOnlyList<PartyMemberSpec>? party = null) =>
        new() { IncomingDamage = true, Deaths = false, EnemyPattern = enemyPattern, Pattern = pattern ?? DamagePattern.Default, Party = party ?? [] };

    [Fact]
    public void A_Healers_Training_Fight_Has_The_Pattern_And_No_Dummy_Slap()
    {
        var result = Sim(Vigour, Training(party: StandardParty), 5, 60);
        Assert.Equal(
            [DamagePattern.MemberHitName, DamagePattern.PartyPulseName, DamagePattern.TankHitName],
            result.PartyDamageTaken!.ByAbility.Select(r => r.Name).Order(StringComparer.Ordinal));
        Assert.All(result.PartyDamageTaken.ByAbility, r => Assert.Equal("Training Dummy 1", r.Creature));
        Assert.DoesNotContain(result.DamageTaken!, r => r.Name == TankingDummy.DummySlapName);
    }

    [Fact]
    public void A_Tanks_Training_Fight_With_Enemy_Pattern_Has_The_Pattern_And_No_Dummy_Casts()
    {
        var result = Sim(Unavoiding, Training(enemyPattern: true), 5, 60, targets: 3);
        Assert.Equal(
            [DamagePattern.AutoAttackName, DamagePattern.MagicHitName, DamagePattern.PhysicalHitName],
            result.DamageTaken!.Select(r => r.Name).Order(StringComparer.Ordinal));
        Assert.All(result.DamageTaken!, r => Assert.Equal("Training Dummy 1", r.Creature));
        // Without the line, the Tanking Dummy slaps (WP07): the wait does no damage, so there is no hit at all.
        Assert.Null(Sim(Unavoiding, Training(), 5, 60).DamageTaken);
    }

    [Fact]
    public void A_Tanks_Pattern_Has_The_Same_Hits_With_1_And_With_5_Training_Dummies()
    {
        // Helena with her default list: her damage, procs and heals differ with 5 dummies, and the pattern's hits do not.
        List<(double, string, double)> Hits(int targets)
        {
            var hits = new List<(double, string, double)>();
            var lists = AplParser.ParseScript(DefaultActionLists.Read("Helena", DefaultActionLists.Names("Helena")[0])!);
            new MonteCarloSimulator(() =>
            {
                var hero = HeroImporter.Import(new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500, Armor = 700 });
                hero.OnDamageTaken += (_, hit, ctx) => hits.Add((ctx.CurrentTime.TotalSeconds, hit.AbilityName, hit.Amount));
                return hero;
            }, lists).Run(SimTime.FromSeconds(120), 20, targets, degreeOfParallelism: 1, fight: Training(enemyPattern: true));
            return hits;
        }
        var one = Hits(1);
        Assert.NotEmpty(one);
        Assert.Equal(one, Hits(5));
    }

    [Fact]
    public void Mean_Hps_Rises_And_Overheal_Falls_With_Damage_Scale()
    {
        // A tank_hit of 5% of the tank's max health each 2 s, and Test Heal of 10% of a member's max health at each cast: more than the tank loses at each scale.
        var pattern = DamagePattern.Default with { TankHit = 0.05, TankHitInterval = 2, PartyPulse = 0, MemberHit = 0 };
        var results = new[] { 0.5, 1, 1.5, 2 }.Select(scale => (scale, Sim(Vigour, Training(pattern with { Scale = scale }, party: StandardParty), 50, 120, healShare: 0.1))).ToList();
        foreach (var (scale, r) in results) output.WriteLine($"damage_scale {scale}: MeanHps {r.MeanHps:F1}, OverhealShare {r.OverhealShare:F4}");
        for (int i = 1; i < results.Count; i++)
        {
            Assert.True(results[i].Item2.MeanHps > results[i - 1].Item2.MeanHps);
            Assert.True(results[i].Item2.OverhealShare < results[i - 1].Item2.OverhealShare);
        }
    }

    [Fact]
    public void A_Healers_Defaults_Take_Tank_Hit_Over_Its_Interval_Of_The_Tanks_Max_Health_A_Second()
    {
        const double seconds = 600;
        var result = Sim(Vigour, Training(party: StandardParty), 100, seconds);
        var row = result.PartyDamageTaken!.ByAbility.Single(r => r.Name == DamagePattern.TankHitName);
        double tankMax = GameHeroData.ByName("Helena")!.BaseMaxHealth(600);
        double perSecond = row.Amount / seconds / tankMax;
        output.WriteLine($"tank_hit: {perSecond:F5} of the tank's max health a second against {0.08430 / 1.670:F5}");
        Assert.InRange(perSecond, 0.08430 / 1.670 * 0.95, 0.08430 / 1.670 * 1.05);
        // deaths=false: the tank sits at 1 health and every hit counts whole.
        Assert.Equal(row.Unmitigated, row.Amount, 3);
    }

    [Fact]
    public void A_Tanks_Defaults_Have_The_Sum_Of_Each_Kinds_Base_Amount_Over_Its_Interval_As_Unmitigated_Dtps()
    {
        const double seconds = 600;
        var result = Sim(Unavoiding, Training(enemyPattern: true), 100, seconds);
        double expected = 175.45 * (174.360 / 0.888 + 341.026 / 9.624 + 116.892 / 2.569);
        output.WriteLine($"MeanUnmitigatedDtps {result.MeanUnmitigatedDtps:F1} against {expected:F1}");
        Assert.InRange(result.MeanUnmitigatedDtps!.Value, expected * 0.95, expected * 1.05);
    }
}
