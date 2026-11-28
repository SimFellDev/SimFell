using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Heroes.Xavian.Abilities;
using FellowshipSim.Core.Heroes.Xavian.Talents;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>Smoke tests of Xavian's defensive abilities and talents (WP14), each value a number.</summary>
public class XavianDefensiveTests
{
    private static SimulationContext Fight(params int[] talents)
    {
        var build = new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 };
        foreach (var t in talents) build.Talents.Add(t);
        var ctx = new SimulationContext(HeroImporter.Import(build)) { Deaths = false };
        ctx.MakeParty([new PartyMemberSpec("Leafy", Role.Dps, "Rime", 600, 300)]);
        ctx.AddEnemy(1, 1_000_000, "Enemy");
        ((Xavian)ctx.Player).ResetForIteration();
        ctx.Player.BeginFight(ctx);
        return ctx;
    }

    private static double Stat(SimulationContext ctx, StatType type) => ctx.MemberStat(ctx.HeroMember, type);

    private static void Cast(SimulationContext ctx, Ability ability, double runSeconds = 0.5)
    {
        Assert.True(ctx.BeginCast(ctx.Player, ability, ctx.ActiveEnemies[0]).Succeeded);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(runSeconds));
    }

    /// <summary>Fortress in the Sands (legendary power 579): effect 3367, IncomingDamageMultiplier × 0.8 with Solar Shield.</summary>
    [Fact]
    public void Fortress_In_The_Sands_Takes_20_Percent_Off_Each_Hit_Under_Solar_Shield()
    {
        var build = new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500, LegendaryItemIds = [FortressInTheSands.LegsItemId] };
        var ctx = new SimulationContext(HeroImporter.Import(build)) { Deaths = false };
        ctx.AddEnemy(1, 1_000_000, "Enemy");
        var xavian = (Xavian)ctx.Player;
        xavian.ResetForIteration();
        xavian.BeginFight(ctx);
        Assert.Equal(0.8, FortressInTheSands.ReductionIncomingDamageMultiplier);
        Assert.Equal(1.0, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
        Cast(ctx, xavian.SolarShield);
        Assert.True(xavian.Auras.HasAura(FortressInTheSands.Reduction, ctx.CurrentTime));
        Assert.Equal(0.8, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Brilliant_Flash_At_An_Enemy_Heals_Xavian_For_7_52_Strength()
    {
        var ctx = Fight();
        var xavian = (Xavian)ctx.Player;
        var healed = new List<(HealingDone Done, PartyMember Member)>();
        xavian.OnHealingDone += (h, _, m, _) => healed.Add((h, m));
        ctx.HeroMember.Health.Lose(20000, ctx);
        xavian.GrantSwiftReprieval(ctx);
        Cast(ctx, xavian.BrilliantFlash);
        var (done, member) = Assert.Single(healed);
        Assert.Same(ctx.HeroMember, member);
        // 7.52 × 300 Strength, within the spread of 0.2, a crit times the crit multiplier.
        double raw = done.Amount + done.Overheal;
        double crit = done.IsCrit ? xavian.CritMultiplier(SimTime.Zero) : 1.0;
        Assert.InRange(raw, 2256 * 0.9 * crit - 1e-6, 2256 * 1.1 * crit + 1e-6);
    }

    [Fact]
    public void Solar_Shield_Absorbs_22_998_Strength_And_Takes_Half_Of_A_Hit()
    {
        var ctx = Fight();
        var xavian = (Xavian)ctx.Player;
        Cast(ctx, xavian.SolarShield);
        var absorb = Assert.Single(ctx.HeroMember.Absorbs, a => a.EffectId == SolarShield.BuffEffectId);
        Assert.Equal(22.998 * 300, absorb.Amount, 6);
        Assert.Equal(0.5, absorb.ConsumptionScaler);
        Assert.Equal(8.0, (absorb.EndTime - ctx.CurrentTime).TotalSeconds + 0.5, 3);
    }

    [Fact]
    public void Hallowed_Shield_Adds_1_Percent_A_Stack_After_The_Application()
    {
        var ctx = Fight(HallowedShield.TalentId);
        var xavian = (Xavian)ctx.Player;
        xavian.Auras.Apply(HallowedShield.Buff, ctx.CurrentTime, setStacks: 10);
        var applied = new List<double>();
        xavian.OnAbsorbApplied += (a, _, _) => applied.Add(a.Amount);
        Cast(ctx, xavian.SolarShield);
        // Applied at 6899.4, then × 1.10 for 10 stacks, which the shield consumes.
        Assert.Equal(22.998 * 300, Assert.Single(applied), 6);
        Assert.Equal(22.998 * 300 * 1.10, ctx.HeroMember.Absorbs.Single().Amount, 6);
        Assert.Equal(0, xavian.Auras.GetStacks(HallowedShield.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void Magic_Ward_Is_Magic_Damage_Taken_Times_0_7_For_4_Seconds()
    {
        var ctx = Fight(MagicWard.TalentId);
        Cast(ctx, ((Xavian)ctx.Player).SolarShield, 0.1);
        Assert.Equal(0.9 * 0.7, Stat(ctx, StatType.MagicalIncomingDamageMultiplier), 9);
        ctx.RunUntil(SimTime.FromSeconds(4.2));
        Assert.Equal(0.9, Stat(ctx, StatType.MagicalIncomingDamageMultiplier), 9);
    }

    [Fact]
    public void The_Tank_Passive_Is_Physical_And_Magic_Damage_Taken_Times_0_9()
    {
        var ctx = Fight();
        Assert.Equal(0.9, Stat(ctx, StatType.PhysicalIncomingDamageMultiplier), 9);
        Assert.Equal(0.9, Stat(ctx, StatType.MagicalIncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Decree_Of_The_Sun_Is_Immunity_For_3_Seconds_Then_Half_Damage_For_5_And_Heals_The_Party_8_Times()
    {
        var ctx = Fight();
        var xavian = (Xavian)ctx.Player;
        xavian.Resources.Get(Hero.SpiritPoints).Current = 100;
        var heals = new List<(double At, PartyMember Member, HealingDone Done)>();
        xavian.OnHealingDone += (h, a, m, c) => { if (a is DecreeOfTheSun) heals.Add((c.CurrentTime.TotalSeconds, m, h)); };
        foreach (var m in ctx.Party) m.Health.Lose(30000, ctx);
        Cast(ctx, xavian.GetAbility<DecreeOfTheSun>()!, 0.1);
        Assert.Equal(0.0, Stat(ctx, StatType.DamageMitigationScale));
        ctx.RunUntil(SimTime.FromSeconds(3.5));
        Assert.Equal(1.0, Stat(ctx, StatType.DamageMitigationScale));
        Assert.Equal(0.5, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
        ctx.RunUntil(SimTime.FromSeconds(8.5));
        Assert.Equal(1.0, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
        // A pulse a second for 8 seconds on both members: 16 heals of 1.54 × 300 Strength within the spread.
        Assert.Equal(16, heals.Count);
        Assert.Equal(8, heals.Count(h => h.Member.IsHero));
        foreach (var (_, _, done) in heals)
        {
            double crit = done.IsCrit ? xavian.CritMultiplier(SimTime.Zero) : 1.0;
            Assert.InRange(done.Amount + done.Overheal, 462 * 0.9 * crit - 1e-6, 462 * 1.1 * crit + 1e-6);
        }
    }

    [Fact]
    public void Shining_Halo_Is_Damage_Taken_Times_0_8_While_It_Is_Up()
    {
        var ctx = Fight();
        Cast(ctx, ((Xavian)ctx.Player).ShiningHalo, 0.1);
        Assert.Equal(0.8, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
        ctx.RunUntil(SimTime.FromSeconds(13.6));
        Assert.Equal(1.0, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Parry_Is_The_Records_0_05_Aura_Of_Solaces_0_08_And_Vanguards_0_10()
    {
        var ctx = Fight(VanguardOfVengeance.TalentId);
        Assert.Equal(0.15, Stat(ctx, StatType.ParryChance), 9);
        Cast(ctx, ((Xavian)ctx.Player).AuraOfSolace, 0.1);
        Assert.Equal(0.23, Stat(ctx, StatType.ParryChance), 9);
    }

    [Fact]
    public void Blinded_Gives_0_2_Parry_A_Stack_Against_Its_Enemy_And_A_Parry_Takes_A_Stack()
    {
        var ctx = Fight();
        var xavian = (Xavian)ctx.Player;
        var enemy = ctx.ActiveEnemies[0];
        enemy.Auras.Apply(BlindingSlash.Blinded, ctx.CurrentTime);
        enemy.Auras.Apply(BlindingSlash.Blinded, ctx.CurrentTime);
        Assert.Equal(800.0, BlindingSlash.Blinded.Duration.TotalSeconds);
        var outcomes = new ScriptedOutcome(ctx.Outcomes, IncomingHitOutcome.Parry);
        ctx.Outcomes = outcomes;
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Attack", 1000, DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags));
        // The hit's outcome rolls after the aura follows the attacker's 2 stacks: 0.05 + 2 × 0.2 at the roll.
        Assert.Equal(0.45, outcomes.ParryChance, 9);
        Assert.Equal(1, enemy.Auras.GetStacks(BlindingSlash.Blinded, ctx.CurrentTime));
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Attack", 1000, DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags));
        Assert.Equal(0.25, outcomes.ParryChance, 9);
        Assert.Equal(0, enemy.Auras.GetStacks(BlindingSlash.Blinded, ctx.CurrentTime));
    }

    [Fact]
    public void Shifting_Spectrum_Is_Damage_Taken_Times_0_8_At_40_Percent_Health_Or_Below()
    {
        var ctx = Fight(ShiftingSpectrum.TalentId);
        var member = ctx.HeroMember;
        Assert.Equal(1.0, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
        member.Health.Lose(member.Health.Max * 0.6, ctx);
        Assert.Equal(0.8, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
        member.Health.Restore(member.Health.Max * 0.1, ctx);
        Assert.Equal(1.0, Stat(ctx, StatType.IncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Tempered_Descent_Is_Armor_Times_1_4_And_Invictus_Armor_Times_One_And_Expertise()
    {
        var ctx = Fight(TemperedDescent.TalentId, Invictus.TalentId);
        var xavian = (Xavian)ctx.Player;
        double armor = Stat(ctx, StatType.Armor);
        xavian.Auras.Apply(TemperedDescent.Buff, ctx.CurrentTime);
        Assert.Equal(armor * 1.4, Stat(ctx, StatType.Armor), 6);
        xavian.Auras.Remove(TemperedDescent.Buff, ctx.CurrentTime);
        xavian.Auras.Apply(AuraDef.Internal("Test Expertise", 0, 1, StatModifier.Add(StatType.Expertise, 0.2)), ctx.CurrentTime);
        Cast(ctx, xavian.SolarShield, 0.1);
        Assert.Equal(armor * 1.2, Stat(ctx, StatType.Armor), 6);
    }

    [Fact]
    public void Sunburn_And_Blinding_Horizon_Lower_Their_Enemys_Hits_On_Xavian()
    {
        var ctx = Fight(SolarBurn.TalentId);
        var xavian = (Xavian)ctx.Player;
        xavian.EnemyAuraDependencies.Add((SolarGlare.Debuff, SolarGlare.SelfReduction));
        var enemy = ctx.ActiveEnemies[0];
        var other = ctx.AddEnemy(2, 1_000_000, "Other");
        var sunburn = xavian.EnemyAuraDependencies.First(d => d.Self == SolarBurn.SelfReduction).Debuff;
        enemy.Auras.Apply(sunburn, ctx.CurrentTime);
        enemy.Auras.Apply(SolarGlare.Debuff, ctx.CurrentTime);
        var hit = new IncomingHit(enemy, 1, "Bolt", 1000, DamageSchool.Magic, TestFlags.NoRoll);
        // 1000 × 0.9 (Sunburn) × 0.8 (Blinding Horizon) × 0.9 (the tank passive).
        Assert.Equal(1000 * 0.9 * 0.8 * 0.9, ctx.DealDamageTo(ctx.HeroMember, hit).Amount, 6);
        // The other enemy has neither: 1000 × 0.9.
        Assert.Equal(900, ctx.DealDamageTo(ctx.HeroMember, hit with { Enemy = other }).Amount, 6);
    }

    [Fact]
    public void Healing_Halo_Heals_The_Least_Healthy_Member_For_0_3_Of_A_Pulse()
    {
        var ctx = Fight(HealingHalo.TalentId);
        var xavian = (Xavian)ctx.Player;
        ctx.Party[1].Health.Lose(ctx.Party[1].Health.Max * 0.5, ctx);
        var healed = new List<(PartyMember Member, double Raw)>();
        xavian.OnHealingDone += (h, _, m, _) => healed.Add((m, h.Amount + h.Overheal));
        double dealt = 0;
        xavian.ShiningHalo.Pulsed += (_, d) => dealt = d;
        Cast(ctx, xavian.ShiningHalo, 0.1);
        var (member, raw) = Assert.Single(healed);
        Assert.Same(ctx.Party[1], member);
        Assert.Equal(dealt * 0.3, raw, 6);
    }

    [Fact]
    public void Solaris_Deals_0_05_Of_Xavians_Overhealing_On_Himself_Half_A_Second_Later()
    {
        var ctx = Fight();
        var xavian = (Xavian)ctx.Player;
        var hits = new List<(double At, double Damage)>();
        xavian.OnDamageDealtBy(Xavian.SolarisLogId, (in DamageContext d) => hits.Add((d.Timestamp.TotalSeconds, d.Amount)));
        var heal = new TestHeal(xavian);
        ctx.ApplyHeal(xavian, heal, ctx.HeroMember, 10_000, canCrit: false, 0, 1, 0);
        ctx.RunUntil(SimTime.FromSeconds(1));
        var (at, damage) = Assert.Single(hits);
        Assert.Equal(0.5, at, 3);
        Assert.Equal(500, damage, 6);
    }

    private sealed class TestHeal(Hero owner) : Ability(owner, 99999, "Test Heal")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    /// <summary>An outcome source with one outcome for every hit, which keeps the parry chance it was asked with.</summary>
    private sealed class ScriptedOutcome(IOutcomeSource inner, IncomingHitOutcome outcome) : Functional.OutcomeSourceDecorator(inner)
    {
        public double ParryChance { get; private set; }

        public override IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx)
        {
            ParryChance = chances.Parry;
            return outcome;
        }
    }
}
