using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class DamageTakenTests
{
    private const EffectCalculationFlags AllFlags = EffectCalculationFlags.Miss | EffectCalculationFlags.Dodge | EffectCalculationFlags.Parry
        | EffectCalculationFlags.Block | EffectCalculationFlags.Crit | EffectCalculationFlags.Armor | EffectCalculationFlags.Avoidance
        | EffectCalculationFlags.AoeMultiplier | TestFlags.NoRoll;

    private readonly record struct IncomingFight(SimulationContext Ctx, ScriptedIncomingHits Script, EnemyTarget Enemy);

    private readonly record struct WardMultiplier(AuraDef Aura, double Multiplier);

    private readonly record struct RaisedDamage(DamageTaken Taken, IncomingHit Hit);

    private readonly record struct HitReading(string Name, double Time, double Amount, bool Crit);

    private readonly record struct CastReading(string Name, double Time);

    private static IncomingFight Fight(string hero = "Rime", double armor = 539, double stamina = 500)
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = hero, Armor = armor, Stamina = stamina }));
        var script = new ScriptedIncomingHits(ctx.Outcomes);
        ctx.Outcomes = script;
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        return new IncomingFight(ctx, script, enemy);
    }

    private static IncomingHit Hit(EnemyTarget enemy, double amount, EffectCalculationFlags flags, DamageSchool school = DamageSchool.Physical) =>
        new(enemy, 1, "Attack", amount, school, flags);

    private static void Give(SimulationContext ctx, params StatModifier[] modifiers) =>
        ctx.Player.Auras.Apply(AuraDef.Internal("Test " + string.Join(",", modifiers.Select(m => m.Type)), 0, 1, modifiers), SimTime.Zero);

    [Fact]
    public void Armor_539_Leaves_0_708_Of_A_Hit()
    {
        Assert.Equal(0.70765, DamageTakenFormula.ArmorMultiplier(539), 5);
        Assert.Equal(0.708, DamageTakenFormula.ArmorMultiplier(539), 3);
        Assert.Equal(DamageTakenFormula.ArmorMultiplier(539), DamageTakenFormula.ArmorMultiplier(539.9));
        Assert.Equal(1.0, DamageTakenFormula.ArmorMultiplier(0));
    }

    [Fact]
    public void The_Armor_Term_Is_Under_Its_Flag()
    {
        var (ctx, _, enemy) = Fight();

        Assert.Equal(707.65, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.Armor)).Amount, 2);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll)).Amount, 6);
    }

    [Fact]
    public void The_Avoidance_Term_Is_Under_Its_Flag_And_Stops_At_0()
    {
        var (ctx, _, enemy) = Fight();
        Give(ctx, StatModifier.Add(StatType.Avoidance, 0.2));

        Assert.Equal(800, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.Avoidance)).Amount, 6);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll)).Amount, 6);

        Give(ctx, StatModifier.Add(StatType.Avoidance, 1.0));
        Assert.Equal(0, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.Avoidance)).Amount, 6);
    }

    [Fact]
    public void The_Incoming_Damage_Multiplier_Is_Under_Its_Flag()
    {
        var (ctx, _, enemy) = Fight();
        Give(ctx, StatModifier.More(StatType.IncomingDamageMultiplier, 0.5));

        Assert.Equal(500, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.IncomingMultipliers)).Amount, 6);
        Assert.Equal(500, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.IncomingMultipliers, DamageSchool.Magic)).Amount, 6);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationPresets.FlatTrue.Flags)).Amount, 6);
    }

    [Fact]
    public void Each_School_Has_Its_Own_Reduction_And_Multiplier_Each_Under_Its_Flag()
    {
        var (ctx, _, enemy) = Fight();
        Give(ctx, StatModifier.Add(StatType.PhysicalDamageReduction, 0.1), StatModifier.More(StatType.PhysicalIncomingDamageMultiplier, 0.9));
        Give(ctx, StatModifier.Add(StatType.MagicDamageReduction, 0.25), StatModifier.More(StatType.MagicalIncomingDamageMultiplier, 0.6));
        var physical = DamageTakenFormula.SchoolFlags(DamageSchool.Physical);
        var magic = DamageTakenFormula.SchoolFlags(DamageSchool.Magic);

        Assert.Equal(810, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, physical)).Amount, 6);
        Assert.Equal(450, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, magic, DamageSchool.Magic)).Amount, 6);
        Assert.Equal(900, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.PhysicalDamageReduction)).Amount, 6);
        Assert.Equal(600, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.MagicalIncomingDamageMultiplier, DamageSchool.Magic)).Amount, 6);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, physical, DamageSchool.Magic)).Amount, 6);

        Give(ctx, StatModifier.Add(StatType.PhysicalDamageReduction, 2.0));
        Assert.Equal(0, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, physical)).Amount, 6);
    }

    [Fact]
    public void The_Aoe_Multiplier_Is_Under_Its_Flag()
    {
        var (ctx, _, enemy) = Fight();
        Give(ctx, StatModifier.More(StatType.AoeIncomingDamageMultiplier, 0.7));

        Assert.Equal(700, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.AoeMultiplier)).Amount, 6);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll)).Amount, 6);
    }

    [Fact]
    public void A_Blocked_Hit_Takes_The_Block_Multiplier_And_A_Flat_Share_Of_Armor()
    {
        var (ctx, script, enemy) = Fight("Helena");
        script.Outcome = IncomingHitOutcome.Block;

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.Block | EffectCalculationFlags.Armor));
        Assert.Equal(IncomingHitOutcome.Block, taken.Outcome);
        Assert.Equal(485.27, taken.Amount, 2);
        Assert.Equal(222.38, taken.Blocked, 2);
        Assert.Equal(514.73, taken.Mitigated, 2);

        Assert.Equal(1, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 50, EffectCalculationFlags.Block)).Amount, 6);
    }

    [Fact]
    public void The_Terms_Apply_In_The_Games_Order()
    {
        var (ctx, script, enemy) = Fight("Helena");
        script.Outcome = IncomingHitOutcome.Block;
        Give(ctx, StatModifier.Add(StatType.Avoidance, 0.1), StatModifier.More(StatType.IncomingDamageMultiplier, 0.8),
            StatModifier.Add(StatType.PhysicalDamageReduction, 0.05), StatModifier.More(StatType.PhysicalIncomingDamageMultiplier, 0.9),
            StatModifier.More(StatType.AoeIncomingDamageMultiplier, 0.75), StatModifier.More(StatType.DamageMitigationScale, 0.5));
        ctx.HeroMember.AddAbsorb(new Absorb(ctx.Player, 1, 20, 1.0, SimTime.FromSeconds(10)));

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, AllFlags));

        var crit = 1000.0;
        var formula = crit * DamageTakenFormula.ArmorMultiplier(539) * 0.9 * 0.8 * 0.95 * 0.9 * 0.75;
        var blocked = formula * 0.8 - 539 * 0.15;
        Assert.Equal(crit, taken.Unmitigated, 6);
        Assert.Equal(20, taken.Absorbed, 6);
        Assert.Equal(70.264, blocked * 0.5 - 20, 3);
        Assert.Equal(blocked * 0.5 - 20, taken.Amount, 6);
        Assert.Equal(taken.Unmitigated, taken.Amount + taken.Mitigated + taken.Absorbed, 6);
        Assert.Equal(ctx.HeroMember.Health.Max - taken.Amount, ctx.HeroMember.Health.Current, 6);
    }

    [Theory]
    [InlineData(0.0, 0.0, 0.0, 800.0)]
    [InlineData(0.5, 500.0, 0.0, 300.0)]
    public void Absorbs_Take_The_Hit_After_The_Damage_Mitigation_Scale(double scale, double absorbed, double amount, double left)
    {
        var (ctx, script, enemy) = Fight();
        Give(ctx, StatModifier.More(StatType.DamageMitigationScale, scale));
        var absorb = new Absorb(ctx.Player, 1, 800, 1.0, SimTime.FromSeconds(10));
        ctx.HeroMember.AddAbsorb(absorb);

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll));

        Assert.Equal(absorbed, taken.Absorbed, 6);
        Assert.Equal(amount, taken.Amount, 6);
        Assert.Equal(1000 * (1 - scale), taken.Mitigated, 6);
        Assert.Equal(left, absorb.Amount, 6);
        if (scale == 0.0) Assert.Empty(script.AbsorbCritChances);
    }

    public static TheoryData<string> Immunities => ["The Mountain: Immune"];

    [Theory]
    [MemberData(nameof(Immunities))]
    public void An_Immune_Hero_Keeps_Its_Absorbs(string name)
    {
        var (ctx, _, enemy) = Fight();
        AuraDef[] immunities = [Core.Heroes.Xavian.Abilities.DecreeOfTheSun.Immunity, Core.Customization.ProtectiveEnchants.TheMountain.Immunity];
        ctx.Player.Auras.Apply(immunities.Single(a => a.Name == name), SimTime.Zero);
        var absorb = new Absorb(ctx.Player, 1, 800, 1.0, SimTime.FromSeconds(10));
        ctx.HeroMember.AddAbsorb(absorb);
        var health = ctx.HeroMember.Health.Current;

        for (var i = 0; i < 3; i++) ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll));

        Assert.Equal(800, absorb.Amount, 6);
        Assert.Equal(health, ctx.HeroMember.Health.Current, 6);
    }

    [Fact]
    public void A_Hit_Divides_Over_Two_Absorbs_By_Their_Consumption_Scalers()
    {
        var (ctx, _, enemy) = Fight();
        var full = new Absorb(ctx.Player, 1, 100, 1.0, SimTime.FromSeconds(10));
        var half = new Absorb(ctx.Player, 2, 100, 0.5, SimTime.FromSeconds(10));
        ctx.HeroMember.AddAbsorb(full);
        ctx.HeroMember.AddAbsorb(half);
        Assert.Equal(200, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 120, TestFlags.NoRoll));
        Assert.Equal(120, taken.Absorbed, 6);
        Assert.Equal(0, taken.Amount, 6);
        Assert.Equal(40, full.Amount, 6);
        Assert.Equal(70, half.Amount, 6);
        Assert.Equal(110, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
        Assert.Equal(ctx.HeroMember.Health.Max, ctx.HeroMember.Health.Current);
    }

    [Fact]
    public void An_Absorb_Ending_Inside_A_Hit_Passes_The_Rest_Of_Its_Share_On()
    {
        var (ctx, _, enemy) = Fight();
        var small = new Absorb(ctx.Player, 1, 10, 1.0, SimTime.FromSeconds(10));
        var large = new Absorb(ctx.Player, 2, 1000, 0.5, SimTime.FromSeconds(10));
        ctx.HeroMember.AddAbsorb(small);
        ctx.HeroMember.AddAbsorb(large);

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 100, TestFlags.NoRoll));
        Assert.Equal(100, taken.Absorbed, 6);
        Assert.Equal(0, small.Amount, 6);
        Assert.Equal(955, large.Amount, 6);
        Assert.Equal([large], ctx.HeroMember.Absorbs);

        ctx.HeroMember.AddAbsorb(new Absorb(ctx.Player, 3, 500, 1.0, SimTime.Zero));
        var through = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 2000, TestFlags.NoRoll));
        Assert.Equal(1910, through.Absorbed, 6);
        Assert.Equal(90, through.Amount, 6);
        Assert.Empty(ctx.HeroMember.Absorbs);
    }

    [Fact]
    public void Multiply_Compound_And_Multiply_Additive_Stack_As_The_Game_Does()
    {
        var (ctx, _, enemy) = Fight();

        Give(ctx, StatModifier.Increased(StatType.IncomingDamageMultiplier, 0.8));
        ctx.Player.Auras.Apply(AuraDef.Internal("Second increased", 0, 1, StatModifier.Increased(StatType.IncomingDamageMultiplier, 0.8)), SimTime.Zero);
        Assert.Equal(600, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll)).Amount, 6);

        ctx.Player.Auras.Apply(AuraDef.Internal("First more", 0, 1, StatModifier.More(StatType.IncomingDamageMultiplier, 0.8)), SimTime.Zero);
        ctx.Player.Auras.Apply(AuraDef.Internal("Second more", 0, 1, StatModifier.More(StatType.IncomingDamageMultiplier, 0.8)), SimTime.Zero);
        Assert.Equal(384, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll)).Amount, 6);
    }

    [Fact]
    public void The_Heros_Defensive_Auras_Change_The_Damage_It_Takes()
    {
        foreach (var (aura, multiplier) in new[] { new WardMultiplier(FrostWard.Buff, 0.6), new WardMultiplier(ShadowWard.Buff, 0.6), new WardMultiplier(Chronoshift.Barrier, 0.5), new WardMultiplier(MartialInitiative.Buff, 0.85) })
        {
            var (ctx, _, enemy) = Fight();
            ctx.Player.Auras.Apply(aura, SimTime.Zero);
            Assert.Equal(1000 * multiplier, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, TestFlags.NoRoll)).Amount, 6);
        }
    }

    [Fact]
    public void A_Hit_To_0_Health_Kills_The_Member()
    {
        var (ctx, _, enemy) = Fight();
        var died = 0;
        ctx.HeroMember.Died += (_, _) => died++;
        var max = ctx.HeroMember.Health.Max;

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, max + 5000, TestFlags.NoRoll));

        Assert.Equal(max + 5000, taken.Amount, 6);
        Assert.True(ctx.HeroMember.Health.IsDead);
        Assert.Equal(0, ctx.HeroMember.Health.Current);
        Assert.Equal(1, died);
        Assert.Equal(default, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 100, TestFlags.NoRoll)));
    }

    [Theory]
    [InlineData(IncomingHitOutcome.Miss)]
    [InlineData(IncomingHitOutcome.Dodge)]
    [InlineData(IncomingHitOutcome.Parry)]
    public void A_Miss_A_Dodge_And_A_Parry_Are_Hits_Of_0(IncomingHitOutcome outcome)
    {
        var (ctx, script, enemy) = Fight();
        script.Outcome = outcome;
        DamageTaken? raised = null;
        ctx.HeroMember.DamageTaken += (_, taken, _, _) => raised = taken;

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, AllFlags));

        Assert.Equal(new DamageTaken(0, 0, 0, 0, 0, outcome, Avoided: 1000), taken);
        Assert.Equal(taken, raised);
        Assert.Equal(ctx.HeroMember.Health.Max, ctx.HeroMember.Health.Current);
    }

    [Fact]
    public void An_Avoided_Hit_Has_Its_Amount_Before_The_Enemys_Damage_Scale()
    {
        var (ctx, script, enemy) = Fight();
        script.Outcome = IncomingHitOutcome.Dodge;

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 800, AllFlags) with { EnemyDamageScale = 0.8 });

        Assert.Equal(1000, taken.Avoided, 6);
        Assert.Equal(0, taken.Debuffed);
    }

    [Theory]
    [InlineData(IncomingHitOutcome.Crit)]
    [InlineData(IncomingHitOutcome.Block)]
    public void A_Landed_Hits_Mitigation_Is_The_Sum_Of_Its_Kinds_And_An_Enemy_Debuff_Is_Apart(IncomingHitOutcome outcome)
    {
        var (ctx, script, enemy) = Fight();
        script.Outcome = outcome;

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 800, AllFlags) with { EnemyDamageScale = 0.8 });

        Assert.Equal(taken.Unmitigated * 0.25, taken.Debuffed, 6);
        Assert.True(taken.Armor > 0);
        Assert.Equal(taken.Mitigated, taken.Armor + taken.Avoidance + taken.Blocked + taken.DamageReduction, 6);
        Assert.Equal(taken.Unmitigated, taken.Amount + taken.Mitigated + taken.Absorbed, 6);
    }

    [Fact]
    public void An_Enemy_Damage_Scale_Above_1_Is_No_Debuff()
    {
        var (ctx, _, enemy) = Fight();

        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1200, AllFlags) with { EnemyDamageScale = 1.2 });

        Assert.Equal(0, taken.Debuffed);
        Assert.Equal(1200, taken.Unmitigated, 6);
    }

    [Fact]
    public void A_Hit_And_A_Crit_Have_Their_Outcomes()
    {
        var (ctx, script, enemy) = Fight();
        RaisedDamage? raised = null;
        ctx.HeroMember.DamageTaken += (_, taken, hit, _) => raised = new RaisedDamage(taken, hit);

        var hit = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, AllFlags));
        Assert.Equal(IncomingHitOutcome.Hit, hit.Outcome);
        Assert.Equal(1000, hit.Unmitigated, 6);
        Assert.Equal(707.65, hit.Amount, 2);
        Assert.Equal(292.35, hit.Mitigated, 2);
        Assert.Equal(hit, raised!.Value.Taken);
        Assert.Equal("Attack", raised.Value.Hit.AbilityName);

        script.Outcome = IncomingHitOutcome.Crit;
        Assert.Equal(1.2, enemy.CritMultiplier);
        var crit = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, AllFlags));
        Assert.Equal(IncomingHitOutcome.Crit, crit.Outcome);
        Assert.Equal(1200, crit.Unmitigated, 6);
        Assert.Equal(849.18, crit.Amount, 2);
    }

    [Fact]
    public void A_Block_Is_A_Slot_Of_The_Table_Ahead_Of_The_Crit()
    {
        var chances = new IncomingHitChances(0.05, 0.05, 0.05, 0.15, 0.5);
        var rng = new SimulationRng(5);
        var counts = new Dictionary<IncomingHitOutcome, int>();
        for (var i = 0; i < 100_000; i++)
        {
            var outcome = IncomingRolls.Outcome(rng, chances);
            counts[outcome] = counts.GetValueOrDefault(outcome) + 1;
        }
        Assert.InRange(counts[IncomingHitOutcome.Miss], 4_700, 5_300);
        Assert.InRange(counts[IncomingHitOutcome.Block], 14_500, 15_500);
        Assert.InRange(counts[IncomingHitOutcome.Crit], 49_500, 50_500);
        Assert.InRange(counts[IncomingHitOutcome.Hit], 19_500, 20_500);
    }

    [Fact]
    public void A_Member_Casting_Or_Channeling_Cannot_Dodge_Parry_Or_Block()
    {
        var (ctx, script, enemy) = Fight();
        ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, AllFlags));
        ctx.BeginCast(ctx.Player, ctx.Player.GetAbility<FrostBolt>()!, enemy, force: true);
        Assert.NotNull(ctx.Player.CurrentCast);

        ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, AllFlags));

        Assert.Equal(new IncomingHitChances(0.05, 0.05, 0, 0, 0), script.Chances[0]);
        Assert.Equal(new IncomingHitChances(0.05, 0, 0, 0, 0), script.Chances[1]);
    }

    [Fact]
    public void A_Hit_Asks_With_The_Members_Chances_Under_Its_Flags()
    {
        var (ctx, script, enemy) = Fight("Helena");

        ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, AllFlags));
        ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.Block | EffectCalculationFlags.Armor));

        Assert.Equal(new IncomingHitChances(0.05, 0.05, 0.05, 0.15, 0), script.Chances[0]);
        Assert.Equal(new IncomingHitChances(0, 0, 0, 0.15, 0), script.Chances[1]);
    }

    [Fact]
    public void Incoming_Hits_Roll_On_The_Party_Rng_Alone()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Helena", Armor = 539, Stamina = 500 });
        var ctx = new SimulationContext(hero) { Deaths = false };
        ctx.SeedRolls(FightSeeds.Of(7)[0]);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        var outcomes = new Dictionary<IncomingHitOutcome, int>();
        for (var i = 0; i < 20_000; i++)
        {
            var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1, AllFlags));
            outcomes[taken.Outcome] = outcomes.GetValueOrDefault(taken.Outcome) + 1;
            ctx.Outcomes.RollIncomingSpread(0.2, ctx);
        }

        var fresh = new SimulationRng();
        fresh.Seed(FightSeeds.Of(7)[0]);
        Assert.Equal(fresh.NextDouble(), ctx.Rng.NextDouble());
        Assert.InRange(outcomes.GetValueOrDefault(IncomingHitOutcome.Dodge), 800, 1200);
        Assert.InRange(outcomes.GetValueOrDefault(IncomingHitOutcome.Parry), 800, 1200);
        Assert.InRange(outcomes.GetValueOrDefault(IncomingHitOutcome.Block), 2800, 3200);
    }

    [Fact]
    public void The_Party_Rng_Is_Seeded_From_The_Fights_Seed()
    {
        var firstContext = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Rime" }));
        var secondContext = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Rime" }));
        firstContext.SeedRolls(FightSeeds.Of(3)[0]);
        secondContext.SeedRolls(FightSeeds.Of(3)[0]);
        var first = firstContext.PartyRng.NextDouble();
        Assert.Equal(first, secondContext.PartyRng.NextDouble());

        var hero = new SimulationRng();
        hero.Seed(FightSeeds.Of(3)[0]);
        Assert.NotEqual(hero.NextDouble(), first);
        Assert.Equal(new SimulationRng(FightSeeds.Of(3)[0].ForParty()).NextDouble(), first);
    }

    [Fact]
    public void The_Incoming_Spread_Is_A_Band_Around_1()
    {
        var rng = new SimulationRng(11);
        var spreads = Enumerable.Range(0, 10_000).Select(_ => IncomingRolls.Spread(rng, 0.2)).ToList();

        Assert.All(spreads, s => Assert.InRange(s, 0.9, 1.1));
        Assert.True(spreads.Min() < 0.91 && spreads.Max() > 1.09);
        Assert.InRange(spreads.Average(), 0.99, 1.01);
        Assert.Equal(1.0, IncomingRolls.Spread(rng, 0));
    }

    [Fact]
    public void Every_Stat_Type_Has_A_Bit_Of_The_Aura_Stat_Mask()
    {
        Assert.True(Enum.GetValues<StatType>().Length <= 64, $"StatType has {Enum.GetValues<StatType>().Length} members; AuraDef.StatMask has 64 bits.");
        var all = AuraDef.Internal("All", 0, 1, Enum.GetValues<StatType>().Select(t => StatModifier.Add(t, 1)).ToArray());
        Assert.All(Enum.GetValues<StatType>(), t => Assert.True(all.Changes(AuraDef.MaskOf(t))));
        Assert.Equal(1UL << (int)StatType.MaxHealth, AuraDef.MaskOf(StatType.MaxHealth));
    }

    [Fact]
    public void A_Members_Formula_Attributes_Come_From_Its_Spec_And_Record()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Rime", Armor = 669 }));
        ctx.MakeParty([new PartyMemberSpec("Tank", Role.Tank, "Helena", 600, 1759)]);
        var tank = ctx.Party[1];

        Assert.Equal(669, ctx.MemberStat(ctx.HeroMember, StatType.Armor));
        Assert.Equal(1759, ctx.MemberStat(tank, StatType.Armor));
        Assert.Equal(0.15, ctx.MemberStat(tank, StatType.BlockChance));
        Assert.Equal(0.05, ctx.MemberStat(tank, StatType.ParryChance));
        Assert.Equal(0.05, ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance));
        Assert.Equal(0, ctx.MemberStat(ctx.HeroMember, StatType.ParryChance));
        Assert.Equal(1, ctx.MemberStat(tank, StatType.IncomingDamageMultiplier));
        Assert.Equal(0.8, ctx.MemberStat(tank, StatType.BlockDamageReductionMultiplier));
        Assert.Equal(tank.Health.Max, ctx.MemberStat(tank, StatType.MaxHealth));
    }

    [Fact]
    public void A_Heros_Damage_Rolls_Are_The_Same_With_And_Without_100_Incoming_Hits()
    {
        var build = new CharacterBuild { Hero = "Rime", Armor = 669, Stamina = 500 };
        var actions = AplParser.ParseScript("actions=frost_bolt");
        var options = new FightOptions { Deaths = false };
        var hits = 0;

        RolledFight Run(bool incoming) => new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            SimulationContext? scheduled = null;
            hero.OnCastStarted += (_, _, _) =>
            {
                var ctx = hero.SimContext!;
                if (!incoming || ReferenceEquals(scheduled, ctx)) return;
                scheduled = ctx;
                var enemy = ctx.AllEnemies[0];
                for (var i = 0; i < 100; i++)
                {
                    ctx.Schedule(SimTime.FromSeconds(0.5 + i * 0.5), c =>
                    {
                        var raw = 100 * c.Outcomes.RollIncomingSpread(0.2, c);
                        c.DealDamageTo(c.HeroMember, new IncomingHit(enemy, 6, "Attack", raw, DamageSchool.Physical, AllFlags));
                        hits++;
                    });
                }
            };
            return hero;
        }, actions).RollFight(0, SimTime.FromSeconds(60), FightSeeds.Of(1), options: options);

        var without = Run(false);
        var with = Run(true);

        Assert.Equal(100, hits);
        Assert.NotEmpty(without.Hits);
        Assert.Equal(without.Hits.Select(h => new HitReading(h.Name, h.Time, h.Amount, h.Crit)), with.Hits.Select(h => new HitReading(h.Name, h.Time, h.Amount, h.Crit)));
        Assert.Equal(without.Casts.Select(c => new CastReading(c.Name, c.Time)), with.Casts.Select(c => new CastReading(c.Name, c.Time)));
    }
}
