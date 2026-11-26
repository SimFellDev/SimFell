using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// Smoke tests of Meiko's defensive abilities and talents in a sim: each value a number, on a Meiko of 300 Agility, the
/// heals and hits scripted.
/// </summary>
public class MeikoDefensiveTests
{
    private static (SimulationContext Ctx, Meiko Meiko, EnemyTarget Enemy, ScriptedIncomingHits Hits) Fight(params int[] talents) =>
        Fight(null, talents);

    private static (SimulationContext Ctx, Meiko Meiko, EnemyTarget Enemy, ScriptedIncomingHits Hits) Fight(int? legendaryItemId, params int[] talents)
    {
        var hero = (Meiko)HeroImporter.Import(new CharacterBuild
        {
            Hero = "Meiko", PrimaryStat = 200, Stamina = 500, Talents = [.. talents],
            LegendaryItemIds = legendaryItemId is { } id ? [id] : [],
        });
        var ctx = new SimulationContext(hero) { Deaths = false };
        ctx.MakeParty([]);
        var hits = new ScriptedIncomingHits(ctx.Outcomes);
        ctx.Outcomes = new ScriptedHeals(hits) { Outcome = new HealOutcome(false, 1.0) };
        var enemy = ctx.AddEnemy(1_000_000_000, 1, "Enemy");
        hero.BeginFight(ctx);
        return (ctx, hero, enemy, hits);
    }

    private static DamageTaken Hit(SimulationContext ctx, EnemyTarget enemy, double amount) =>
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 11, "Strike", amount, DamageSchool.Magic, EffectCalculationFlags.None));

    [Fact]
    public void Spirited_Vortex_Enfeebles_Each_Enemy_It_Hits()
    {
        var (ctx, meiko, enemy, _) = Fight();
        meiko.GetAbility<SpiritedVortex>()!.Activate(ctx, enemy);
        // Effect 2487: the enemy's DamageScale x0.9 for 5 s.
        Assert.Equal(0.9, enemy.DamageScale(ctx.CurrentTime), 9);
        Assert.Equal(5.0, SpiritedVortex.Enfeebled.Duration.TotalSeconds, 9);
        Assert.Equal(2487, SpiritedVortex.EnfeebledEffectId);
    }

    [Fact]
    public void Lashing_Stormkick_And_Earthfist_Barrage_Heal_Half_Their_Damage()
    {
        Assert.Equal(0.5, LashingStormkick.HealDamageShare);
        Assert.Equal(0.5, EarthfistBarrage.HealDamageShare);
        var (ctx, meiko, enemy, _) = Fight();
        ctx.HeroMember.Health.Lose(ctx.HeroMember.Health.Max - 1, ctx);
        double healed = 0, dealt = 0;
        meiko.OnHealingDone += (done, _, _, _) => healed += done.Amount;
        var kick = meiko.GetAbility<LashingStormkick>()!;
        kick.Hit += (in h) => dealt += h.Amount;
        kick.Kick(ctx, enemy, 1.0);
        Assert.True(dealt > 0);
        Assert.Equal(0.5 * dealt, healed, 6);
    }

    [Fact]
    public void Serenitys_Heal_Is_Its_Coefficient_With_Each_Stack()
    {
        // 2.2 x Agility x (1 + 0.4 x stacks): 2.2 at none, 2.2 x 21 = 46.2 at 50.
        Assert.Equal(2.2, Serenity.CoefficientAt(0), 9);
        Assert.Equal(46.2, Serenity.CoefficientAt(50), 9);
        var (ctx, meiko, enemy, _) = Fight();
        ctx.HeroMember.Health.Lose(ctx.HeroMember.Health.Max - 1, ctx);
        for (int i = 0; i < 10; i++) meiko.Auras.Apply(Serenity.Stacks, ctx.CurrentTime);
        HealingDone? done = null;
        var serenity = meiko.GetAbility<Serenity>()!;
        serenity.Healed += (_, h) => done = h;
        serenity.Execute(ctx, enemy);
        var now = ctx.CurrentTime;
        double expected = 2.2 * 5 * meiko.PrimaryAttribute(now) * (1 + meiko.Expertise(now)) * meiko.HealScale(now) * meiko.ClassHealTuning;
        Assert.Equal(expected, done!.Value.Amount, 6);
        Assert.Equal(0, meiko.Auras.GetStacks(Serenity.Stacks, now));
    }

    [Fact]
    public void Resonance_Of_Earth_Takes_A_Fifth_Off_Each_Hit_For_8_Seconds()
    {
        var (ctx, meiko, enemy, _) = Fight(ResonanceOfEarth.TalentId);
        meiko.GetAbility<StoneShield>()!.Execute(ctx, enemy);
        Assert.True(meiko.Auras.HasAura(ResonanceOfEarth.Buff, ctx.CurrentTime));
        Assert.Equal(8.0, ResonanceOfEarth.Buff.Duration.TotalSeconds, 9);
        Assert.Contains(ResonanceOfEarth.Buff.Modifiers, m => m is { Type: StatType.IncomingDamageMultiplier, Value: 0.8, Op: ModifierOp.MultiplyCompound });
    }

    [Fact]
    public void Debilitating_Vortex_Slows_Each_Enemy_It_Hits()
    {
        var (ctx, meiko, enemy, _) = Fight(DebilitatingVortex.TalentId);
        meiko.GetAbility<SpiritedVortex>()!.Activate(ctx, enemy);
        Assert.Equal(0.8, enemy.Auras.Fold(StatType.AttackSpeed, 1.0, ctx.CurrentTime), 9);
        Assert.Equal(5.0, DebilitatingVortex.Debuff.Duration.TotalSeconds, 9);
    }

    [Fact]
    public void Earthbourne_Takes_36_Seconds_Off_Twin_Souls_Bulwark()
    {
        var (ctx, meiko, enemy, _) = Fight(Earthbourne.TalentId);
        var bulwark = meiko.GetAbility<TwinSoulsBulwark>()!;
        bulwark.Execute(ctx, enemy);
        Assert.Equal(180, meiko.GetCooldownRemains(bulwark.Name, ctx.CurrentTime), 6);
        meiko.GetAbility<ShatterEarth>()!.Execute(ctx, enemy);
        // 20% of the 180 s cooldown.
        Assert.Equal(144, meiko.GetCooldownRemains(bulwark.Name, ctx.CurrentTime), 6);
    }

    [Fact]
    public void Stone_Shields_Stones_Soak_A_Share_Of_Each_Hit_Until_They_Break()
    {
        var (ctx, meiko, enemy, _) = Fight();
        var shield = meiko.GetAbility<StoneShield>()!;
        double armor = meiko.Stats.Armor;
        shield.Execute(ctx, enemy);
        var now = ctx.CurrentTime;
        double stone = 8.624 * meiko.PrimaryAttribute(now)
            * (1 + 2 * (meiko.CritChance(now) + meiko.GetHaste(now) + meiko.Expertise(now) + meiko.SpiritPercent(now)));
        Assert.Equal(stone, shield.MaxStoneHealth, 6);
        Assert.Equal(3, shield.StoneCount);
        // Three stones: Armor x (1 + 3 x 0.2); Meiko's damage x0.65.
        Assert.Equal(3, meiko.Auras.GetStacks(StoneShield.Stones, now));
        Assert.Equal(armor * 1.6, ctx.MemberStat(ctx.HeroMember, StatType.Armor), 6);
        Assert.Equal(650, Hit(ctx, enemy, 1000).Amount, 6);
        // The 1.1 s spin: no loss.
        Assert.Equal(stone, shield.StoneHealth[2], 6);
        ctx.RunUntil(now + SimTime.FromSeconds(1.2));
        // A hit of 1000 takes 650 from Meiko and 350 from the newest stone.
        Hit(ctx, enemy, 1000);
        Assert.Equal(stone - 350, shield.StoneHealth[2], 6);
        // A hit past the newest stone's health breaks it, and the rest goes to the next.
        double big = (stone - 350 + 100) / 0.35;
        Hit(ctx, enemy, big);
        Assert.Equal(2, shield.StoneCount);
        Assert.Equal(stone - 100, shield.StoneHealth[1], 3);
        Assert.Equal(2, meiko.Auras.GetStacks(StoneShield.Stones, ctx.CurrentTime));
        // Past every stone: the loss beyond the last is gone, and Meiko takes her whole hits again.
        Hit(ctx, enemy, 1e9);
        Assert.Equal(0, shield.StoneCount);
        Assert.False(meiko.Auras.HasAura(StoneShield.Soak, ctx.CurrentTime));
        Assert.Equal(1000, Hit(ctx, enemy, 1000).Amount, 6);
    }

    [Fact]
    public void Harmonic_Residual_Earthwell_And_Stone_Guard_Change_The_Stones()
    {
        var (ctx, meiko, enemy, _) = Fight(HarmonicResidual.TalentId, Earthwell.TalentId, StoneGuard.TalentId);
        var shield = meiko.GetAbility<StoneShield>()!;
        // Twin Souls: Bulwark cools down, with no Sibling to take the hits.
        var bulwark = meiko.GetAbility<TwinSoulsBulwark>()!;
        bulwark.Execute(ctx, enemy);
        bulwark.Reset();
        shield.Execute(ctx, enemy);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(1.2));
        double stone = shield.MaxStoneHealth;
        // 0.85 of the 350.
        Hit(ctx, enemy, 1000);
        Assert.Equal(stone - 350 * 0.85, shield.StoneHealth[2], 6);
        // Serenity with 10 stacks: no loss for 1 s.
        for (int i = 0; i < 10; i++) meiko.Auras.Apply(Serenity.Stacks, ctx.CurrentTime);
        ctx.HeroMember.Health.Lose(ctx.HeroMember.Health.Max / 2, ctx);
        double restored = 0;
        meiko.OnHealingDone += (done, _, _, _) => restored += done.Amount;
        meiko.GetAbility<Serenity>()!.Execute(ctx, enemy);
        Assert.Equal(ctx.CurrentTime + SimTime.FromSeconds(1.0), shield.NoLossUntil);
        // Stone Guard: 10% of the heal to the newest stone.
        Assert.Equal(Math.Min(stone, stone - 350 * 0.85 + 0.1 * restored), shield.StoneHealth[2], 6);
        double before = shield.StoneHealth[2];
        Hit(ctx, enemy, 1000);
        Assert.Equal(before, shield.StoneHealth[2], 9);
    }

    [Fact]
    public void Spirited_Strikes_Army_Of_One_And_The_Vortex_Change_Meikos_Hits_And_Chances()
    {
        var (ctx, meiko, enemy, _) = Fight();
        double parry = ctx.MemberStat(ctx.HeroMember, StatType.ParryChance);
        double dodge = ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance);
        meiko.Auras.Apply(DoublePalmStrike.Buff, ctx.CurrentTime);
        Assert.Equal(30.0, DoublePalmStrike.Buff.Duration.TotalSeconds, 9);
        Assert.Equal(parry + 0.05, ctx.MemberStat(ctx.HeroMember, StatType.ParryChance), 9);
        // Magic x0.75.
        Assert.Equal(750, Hit(ctx, enemy, 1000).Amount, 6);
        // Army of One: x0.6 more.
        meiko.Auras.Apply(TwinSoulsArmyOfOne.Buff, ctx.CurrentTime);
        Assert.Equal(450, Hit(ctx, enemy, 1000).Amount, 6);
        // The vortex: +0.15 dodge.
        meiko.GetAbility<SpiritedVortex>()!.Activate(ctx, enemy);
        Assert.Equal(dodge + 0.15, ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance), 9);
    }

    [Fact]
    public void Harsh_Winds_Stacks_Dodge_At_Each_Finisher_In_The_Vortex()
    {
        Assert.Equal(2454, HarshWinds.BuffEffectId);
        Assert.Equal(12.0, HarshWinds.Buff.Duration.TotalSeconds, 9);
        var (ctx, meiko, enemy, hits) = Fight(HarshWinds.TalentId);
        double dodge = ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance);
        // No vortex: a finisher gives no stack.
        meiko.GetAbility<DoublePalmStrike>()!.Execute(ctx, enemy);
        Assert.Equal(0, meiko.Auras.GetStacks(HarshWinds.Buff, ctx.CurrentTime));
        // In the vortex: +0.2 a finisher, at most 3 (0.15 of the vortex beside).
        meiko.GetAbility<SpiritedVortex>()!.Activate(ctx, enemy);
        for (int i = 0; i < 4; i++) meiko.GetAbility<DoublePalmStrike>()!.Execute(ctx, enemy);
        Assert.Equal(3, meiko.Auras.GetStacks(HarshWinds.Buff, ctx.CurrentTime));
        Assert.Equal(dodge + 0.15 + 0.6, ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance), 9);
        // A dodge takes every stack.
        hits.Outcome = IncomingHitOutcome.Dodge;
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 11, "Strike", 1000, DamageSchool.Physical,
            EffectCalculationFlags.Dodge | EffectCalculationFlags.Armor));
        Assert.Equal(0, meiko.Auras.GetStacks(HarshWinds.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void A_Vortex_Warden_Of_The_Temple_Enhances_Has_Twice_The_Dodge()
    {
        var (ctx, meiko, enemy, _) = Fight(WardenOfTheTemple.TalentId);
        double dodge = ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance);
        var vortex = meiko.GetAbility<SpiritedVortex>()!;
        vortex.NextDodgeScale = 2;
        vortex.Activate(ctx, enemy);
        Assert.Equal(dodge + 0.30, ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance), 9);
        // The next vortex, not enhanced: +0.15 again.
        vortex.Activate(ctx, enemy);
        Assert.Equal(dodge + 0.15, ctx.MemberStat(ctx.HeroMember, StatType.DodgeChance), 9);
        Assert.Equal(2, WardenOfTheTemple.Constants.TalentConsumedBuffsToDefensiveBuffDurationalAoeDamageBuffDodgeChanceMultiplier);
    }

    [Fact]
    public void Spirit_Armor_Comes_With_Each_Spirit_Refund()
    {
        var (ctx, meiko, _, _) = Fight();
        double armor = ctx.MemberStat(ctx.HeroMember, StatType.Armor);
        meiko.GuaranteedSpiritRefunds.Add(_ => true);
        meiko.Auras.Apply(RisingStorm.Stormfall, ctx.CurrentTime);
        Assert.True(meiko.ConsumeCharge(RisingStorm.Stormfall, ctx));
        Assert.True(meiko.Auras.HasAura(Meiko.SpiritArmor, ctx.CurrentTime));
        Assert.Equal(12.0, Meiko.SpiritArmor.Duration.TotalSeconds, 9);
        Assert.Equal(armor * 1.2, ctx.MemberStat(ctx.HeroMember, StatType.Armor), 6);
    }

    [Fact]
    public void Earthen_Skin_Adds_Four_Fifths_Armor_When_The_Sibling_Ends()
    {
        var (ctx, meiko, enemy, _) = Fight(legendaryItemId: Core.Customization.Legendaries.EarthenSkin.HeadItemId);
        double armor = ctx.MemberStat(ctx.HeroMember, StatType.Armor);
        meiko.GetAbility<TwinSoulsBulwark>()!.Execute(ctx, enemy);
        Hit(ctx, enemy, 1e12);
        Assert.True(meiko.Auras.HasAura(Core.Customization.Legendaries.EarthenSkin.Buff, ctx.CurrentTime));
        Assert.Equal(60.0, Core.Customization.Legendaries.EarthenSkin.Buff.Duration.TotalSeconds, 9);
        Assert.Equal(armor * 1.8, ctx.MemberStat(ctx.HeroMember, StatType.Armor), 6);
    }

    [Fact]
    public void Meikos_Perk_Row_Is_Stone_Shield_And_A_Dragon_Of_6_Percent()
    {
        var meiko = (Meiko)HeroImporter.Import(new CharacterBuild { Hero = "Meiko", PrimaryStat = 200, Stamina = 500 });
        Assert.Equal(new PerkHeroRow(1122, 0.06), meiko.PerkRow);
    }

    [Fact]
    public void A_Tank_Takes_Nine_Tenths_Of_Each_School_And_A_Dps_Hero_The_Whole()
    {
        // A sim's fight starts with ResetForIteration, which puts the passive up.
        var meiko = HeroImporter.Import(new CharacterBuild { Hero = "Meiko", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(meiko) { Deaths = false };
        ctx.MakeParty([]);
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        var enemy = ctx.AddEnemy(1_000_000_000, 1, "Enemy");
        meiko.ResetForIteration();
        meiko.BeginFight(ctx);
        Assert.Equal(0.9, ctx.MemberStat(ctx.HeroMember, StatType.PhysicalIncomingDamageMultiplier), 9);
        Assert.Equal(0.9, ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier), 9);
        Assert.Equal(900, Hit(ctx, enemy, 1000).Amount, 6);
        var rime = HeroImporter.Import(new CharacterBuild { Hero = "Rime", PrimaryStat = 200, Stamina = 500 });
        var dps = new SimulationContext(rime);
        dps.MakeParty([]);
        rime.ResetForIteration();
        rime.BeginFight(dps);
        Assert.Equal(1.0, dps.MemberStat(dps.HeroMember, StatType.MagicalIncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Stagger_Interrupts_A_Cast()
    {
        var (ctx, meiko, enemy, _) = Fight();
        enemy.BeginCast(ctx, "Bolt", 2.0, true, _ => { });
        Assert.True(enemy.IsCasting);
        meiko.GetAbility<Stagger>()!.Execute(ctx, enemy);
        Assert.False(enemy.IsCasting);
    }

    [Fact]
    public void Shattering_Obelisk_Pulses_What_The_Sibling_Gathered()
    {
        var (ctx, meiko, enemy, _) = Fight(ShatteringObelisk.TalentId);
        var bulwark = meiko.GetAbility<TwinSoulsBulwark>()!;
        bulwark.Execute(ctx, enemy);
        double max = bulwark.SiblingMaxHealth;
        double plain = ctx.HeroMember.Health.Max * (1 + 2 * (meiko.CritChance(ctx.CurrentTime) + meiko.GetHaste(ctx.CurrentTime)
            + meiko.Expertise(ctx.CurrentTime) + meiko.SpiritPercent(ctx.CurrentTime)));
        Assert.Equal(plain * 1.5, max, 6);
        var pulses = new List<double>();
        meiko.Talents.OfType<ShatteringObelisk>().Single().Pulsed += (_, amount) => pulses.Add(amount);
        double dealt = 0;
        meiko.OnDamageDealtBy(ShatteringObelisk.PulseLogId, (in DamageContext h) => dealt += h.Amount);
        // A hit taking the Sibling to 60%: a pulse of 0.15 of what it took, dealt on the enemy.
        Hit(ctx, enemy, 0.4 * max / 0.3);
        Assert.Equal(0.15 * 0.4 * max, Assert.Single(pulses), 3);
        Assert.True(dealt > 0);
        // A hit to 25%: the second pulse, of what it gathered since. Its destruction: the third, of the rest.
        Hit(ctx, enemy, 0.35 * max / 0.3);
        Assert.Equal(2, pulses.Count);
        Assert.Equal(0.15 * 0.35 * max, pulses[1], 3);
        Hit(ctx, enemy, 1e12);
        Assert.Equal(3, pulses.Count);
        Assert.Equal(0.15 * 0.25 * max, pulses[2], 3);
    }

    [Fact]
    public void Peacefield_Heals_Eight_Tenths_Of_Serenity_Over_9_Seconds()
    {
        Assert.Equal(0.8, Peacefield.Constants.PercentageOfTotalHeal);
        Assert.Equal(1.5, Peacefield.Constants.TickInterval);
        Assert.Equal(9, Peacefield.TalentDuration);
        var (ctx, meiko, enemy, _) = Fight(Peacefield.TalentId);
        ctx.HeroMember.Health.Lose(ctx.HeroMember.Health.Max - 1, ctx);
        double serenity = 0, hot = 0;
        meiko.OnHealingDone += (done, ability, _, _) =>
        {
            if (ability is Serenity) serenity += done.Amount;
            else if (ability?.Id == 1002256) hot += done.Amount;
        };
        meiko.GetAbility<Serenity>()!.Execute(ctx, enemy);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(20));
        Assert.Equal(0.8 * serenity, hot, 3);
    }

    [Fact]
    public void The_Sibling_Of_Earth_Takes_Meikos_Hits_Until_It_Breaks()
    {
        var (ctx, meiko, enemy, _) = Fight();
        var bulwark = meiko.GetAbility<TwinSoulsBulwark>()!;
        bulwark.Execute(ctx, enemy);
        double max = ctx.HeroMember.Health.Max;
        var now = ctx.CurrentTime;
        // Meiko's max health x (1 + 2 x (crit + haste + expertise + spirit)).
        double sibling = max * (1 + 2 * (meiko.CritChance(now) + meiko.GetHaste(now) + meiko.Expertise(now) + meiko.SpiritPercent(now)));
        Assert.Equal(sibling, bulwark.SiblingMaxHealth, 6);
        // A hit of 10,000: the Sibling takes 0.3 of it and Meiko none.
        var taken = Hit(ctx, enemy, 10_000);
        Assert.Equal(0, taken.Amount, 9);
        Assert.Equal(max, ctx.HeroMember.Health.Current, 9);
        Assert.Equal(sibling - 3000, bulwark.SiblingHealth, 6);
        // A hit past its health breaks it, and the next hit is Meiko's.
        Hit(ctx, enemy, 1e9);
        Assert.False(bulwark.SiblingActive(ctx.CurrentTime));
        Assert.False(meiko.Auras.HasAura(TwinSoulsBulwark.Buff, ctx.CurrentTime));
        Assert.True(Hit(ctx, enemy, 1000).Amount > 0);
    }
}
