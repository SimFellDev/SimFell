using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class VigourTests
{
    private readonly record struct VigourFight(SimulationContext Ctx, Vigour Hero, ScriptedHeals Script);

    private readonly record struct RecordedHeal(int Id, double Raw, PartyMember Member, double Time);

    private readonly record struct RecordedHit(int Id, double Amount, bool Crit);

    private static VigourFight Fight(params int[] talents) => Fight(talents, []);

    private static VigourFight Fight(int[] talents, int[] legendaries)
    {
        var hero = (Vigour)HeroImporter.Import(new CharacterBuild
        {
            Hero = "Vigour", PrimaryStat = 200, Stamina = 500, Talents = talents.ToList(), LegendaryItemIds = legendaries.ToList(),
        });
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty([
            new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700),
            new PartyMemberSpec("Frosty", Role.Dps, "Rime", 500, 300),
            new PartyMemberSpec("Sparky", Role.Dps, "Ardeos", 500, 300)]);
        var script = new ScriptedHeals(new NoDamageSpread(ctx.Outcomes)) { Outcome = new HealOutcome(false, 1.0) };
        ctx.Outcomes = script;
        ctx.AddEnemy(1, 1, "Enemy", maxHealth: 100_000_000);
        hero.CurrentTarget = ctx.ActiveEnemies[0];
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        foreach (var member in ctx.Party) member.Health.Lose(member.Health.Max * 0.9, ctx);
        return new VigourFight(ctx, hero, script);
    }

    private static double Int(Vigour hero) => hero.PrimaryAttribute(SimTime.Zero);

    private static void RunTo(SimulationContext ctx, double seconds)
    {
        ctx.Schedule(SimTime.FromSeconds(seconds) - ctx.CurrentTime, _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(seconds));
    }

    private static List<RecordedHeal> Heals(Vigour hero)
    {
        var heals = new List<RecordedHeal>();
        hero.OnHealingDone += (done, ability, member, ctx) => heals.Add(new RecordedHeal(((ScriptedHeals)ctx.Outcomes).Requests[^1].AbilityId, done.Raw, member, ctx.CurrentTime.TotalSeconds));
        return heals;
    }

    private static List<RecordedHit> Hits(Vigour hero)
    {
        var hits = new List<RecordedHit>();
        hero.OnDamageDealt += (in DamageContext hit) => hits.Add(new RecordedHit(hit.AbilityId, hit.Amount, hit.IsCrit));
        return hits;
    }

    private static double PerCoefficient(List<RecordedHit> hits, int id, double coefficient) =>
        hits.Where(h => h.Id == id && !h.Crit).Select(h => h.Amount / coefficient).DefaultIfEmpty(double.NaN).Average();

    [Fact]
    public void Vigour_Has_His_Record_Mana_And_Runes()
    {
        var (ctx, hero, _) = Fight();
        Assert.Equal(1440, Vigour.Mana.Max);
        Assert.Equal(1440, hero.ManaHeld);
        Assert.Equal(7.2, hero.ManaRegeneration.PerSecond(ctx), 9);
        Assert.Equal(6, Vigour.RadiantRunes.Max);
        Assert.Equal(3, hero.RunesHeld);
        Assert.Equal(18, Vigour.TalentTree.Length);
        Assert.Equal(88, hero.GreaterHeal.ManaCostNow(ctx));
        Assert.Equal(118, hero.CircleOfLight.ManaCostNow(ctx));
        Assert.Equal(2, hero.DawnbreakerOrb.RuneCostNow(ctx));
        Assert.Equal(1, hero.RuneOfRenewal.RuneCostNow(ctx));
        Assert.Equal(1, hero.LuminousBarrier.RuneCostNow(ctx));
    }

    [Fact]
    public void Greater_Heal_Heals_16_524_Intellect()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        hero.GreaterHeal.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(16.524 * Int(hero), heals.Single().Raw, 6);
        Assert.Equal(1440 - 88, hero.ManaHeld, 6);
        Assert.Equal(2.0, hero.GreaterHeal.GetAdjustedCastTime().TotalSeconds, 6);
    }

    [Fact]
    public void Circle_Of_Light_Heals_11_466_Intellect_On_Its_Members()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        hero.CircleOfLight.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.InRange(heals.Count, 3, 4);
        Assert.All(heals, h => Assert.Equal(11.466 * Int(hero), h.Raw, 6));
        Assert.Equal(3.182, CircleOfLight.MembersHealed);
        Assert.Equal(15, hero.GetCooldownRemains(hero.CircleOfLight, ctx.CurrentTime), 3);
    }

    [Fact]
    public void Radiant_Blast_Heals_And_Damages_2_931_Intellect()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        var hits = Hits(hero);
        hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.InRange(heals.Count, 3, 4);
        Assert.All(heals, h => Assert.Equal(2.931 * Int(hero), h.Raw, 6));
        Assert.Single(hits, h => h.Id == RadiantBlast.AbilityId);
        Assert.Equal(3.3, hero.RunesHeld, 6);
        Assert.Equal(10, hero.GetCooldownRemains(hero.RadiantBlast, ctx.CurrentTime), 3);
    }

    [Fact]
    public void Rune_Of_Renewal_Heals_8_971_Intellect_And_Echoes_35_Percent()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 0.01);
        var rune = 8.971 * Int(hero);
        Assert.Equal(rune, heals.Single(h => h.Id == RuneOfRenewal.AbilityId).Raw, 6);
        Assert.DoesNotContain(heals, h => h.Id == RuneOfRenewal.EchoLogId);
        Assert.Equal(2, hero.RunesHeld, 6);
        Assert.True(hero.RuneOfRenewal.HasRune(ctx.HeroMember, ctx.CurrentTime));
        hero.GreaterHeal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 0.02);
        Assert.Equal(16.524 * Int(hero) * 0.35, heals.Where(h => h.Id == RuneOfRenewal.EchoLogId).Last().Raw, 6);
    }

    [Fact]
    public void Luminous_Barrier_Absorbs_12_128_Intellect()
    {
        var (ctx, hero, _) = Fight();
        hero.LuminousBarrier.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(12.128 * Int(hero), hero.LuminousBarrier.ShieldAmount(ctx, 1.0), 6);
        Assert.Equal(12.128 * Int(hero), ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
        Assert.Equal(0.5, LuminousBarrier.ConsumptionScaler);
        Assert.Equal(2, hero.RunesHeld, 6);
        Assert.Equal(20, hero.GetCooldownRemains(hero.LuminousBarrier, ctx.CurrentTime), 3);
    }

    [Fact]
    public void A_Tapped_Rune_Is_Instant_And_A_Held_One_Is_A_Grand_Design()
    {
        var (ctx, hero, _) = Fight();
        Assert.Equal(0, hero.RuneOfRenewal.GetAdjustedCastTime().TotalSeconds, 9);
        Assert.Equal(0, hero.Soulbrand.GetAdjustedCastTime().TotalSeconds, 9);
        Assert.Equal(0, hero.LuminousBarrier.GetAdjustedCastTime().TotalSeconds, 9);
        hero.LuminousBarrier.Held = true;
        Assert.Equal(1.2, hero.LuminousBarrier.GetAdjustedCastTime().TotalSeconds, 9);
        Assert.Equal(2, hero.LuminousBarrier.RuneCostNow(ctx));
        hero.LuminousBarrier.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1, hero.RunesHeld, 6);
        Assert.Equal(4, ctx.Party.Count(m => m.AbsorbAmount(ctx.CurrentTime) > 0));
        Assert.All(ctx.Party, m => Assert.Equal(12.128 * Int(hero) * 0.6, m.AbsorbAmount(ctx.CurrentTime), 6));
        hero.RuneOfRenewal.Held = true;
        Assert.Equal(0, hero.RuneOfRenewal.GetAdjustedCastTime().TotalSeconds, 9);
        Assert.Equal(1, hero.RuneOfRenewal.RuneCostNow(ctx));
    }

    [Fact]
    public void Dawnbreaker_Orbs_Scale_By_The_Target()
    {
        var (ctx, hero, _) = Fight();
        var tank = DawnbreakerOrb.HealScale(ctx.Party[1]);
        Assert.Equal(Math.Clamp(ctx.Party[1].Record.StaminaToMaxHealthMultiplier / Vigour.HeroStaminaToMaxHealthMultiplier, 0.5, 2.0), tank, 9);
        Assert.Equal(1.0, DawnbreakerOrb.HealScale(ctx.HeroMember), 9);
        Assert.Equal(2.5, DawnbreakerOrb.DamageScale(ctx.ActiveEnemies[0]), 9);
        Assert.Equal(7.225, DawnbreakerOrb.Constants.HealIntellectCoefficient, 9);
        Assert.Equal(5.328, DawnbreakerOrb.Constants.DamageIntellectCoefficient, 9);
        Assert.Equal(0.08, DawnbreakerOrb.Constants.ResourceFractionGainPerHit, 9);
        var heals = Heals(hero);
        hero.DawnbreakerOrb.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.InRange(hero.RunesHeld, 1.0, 1.0 + 4 * 0.08 + 1e-9);
        Assert.True(hero.DawnbreakerOrb.IsActive(ctx.CurrentTime));
        RunTo(ctx, 6);
        Assert.False(hero.DawnbreakerOrb.IsActive(ctx.CurrentTime));
        Assert.All(heals.Where(h => h.Id == DawnbreakerOrb.AbilityId),
            h => Assert.Equal(7.225 * Int(hero) * DawnbreakerOrb.HealScale(h.Member), h.Raw, 6));
    }

    private const double KorosHealth = 64028.65, FiendHealth = 7857.38;

    [Theory]
    [InlineData(KorosHealth, 0.8184)]
    [InlineData(FiendHealth, 0.5)]
    public void Dawnbreaker_Orbs_Damage_Scale_In_A_Dungeon_Takes_The_Difficulty_Out_Of_The_Enemys_Health(double hitPoints, double expected)
    {
        var dungeon = new DungeonProfile("Test", 60, [new DungeonPull("1", [new EnemyGroup(1, "Boss", 45, HitPoints: hitPoints, Boss: true)], 60, Final: true)], 40);
        var scales = new List<double>();
        var build = new CharacterBuild { Hero = "Vigour", PrimaryStat = 200, Stamina = 500 };
        new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnDamageDealt += (in DamageContext hit) => scales.Add(DawnbreakerOrb.DamageScale(hit.Target!));
            return hero;
        }, FellowshipSim.Core.APL.AplParser.ParseScript("actions+=/dawnbreaker_orb")).Run(SimTime.FromSeconds(60), iterations: 20, degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon));
        Assert.NotEmpty(scales);
        Assert.All(scales, s => Assert.Equal(expected, s, 4));
    }

    [Theory]
    [InlineData(1, true, 1.67)]
    [InlineData(6, true, 1.67)]
    [InlineData(1, false, 0.97)]
    [InlineData(6, false, 0.97)]
    public void Dawnbreaker_Orbs_Hits_A_Cast_Grow_With_The_Enemies(int enemies, bool lightsReverence, double hitsPerEnemy)
    {
        var (ctx, hero, _) = Fight([], lightsReverence ? [5899] : []);
        for (var i = 2; i <= enemies; i++) ctx.AddEnemy(1, i, "Enemy", maxHealth: 100_000_000);
        var hits = Hits(hero);
        const int Casts = 400;
        for (var i = 0; i < Casts; i++)
        {
            hero.DawnbreakerOrb.Execute(ctx, ctx.ActiveEnemies[0]);
            RunTo(ctx, (i + 1) * 8);
        }
        var mean = hits.Count(h => h.Id == DawnbreakerOrb.AbilityId) / (double)(Casts * enemies);
        Assert.InRange(mean, hitsPerEnemy * 0.88, hitsPerEnemy * 1.12);
    }

    [Fact]
    public void Avatar_Of_Light_Heals_The_Party_4_22_Intellect()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        hero.AvatarOfLight.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(4, heals.Count(h => h.Id == AvatarOfLight.AbilityId));
        Assert.All(heals.Where(h => h.Id == AvatarOfLight.AbilityId), h => Assert.Equal(4.22 * Int(hero), h.Raw, 6));
        Assert.True(hero.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime));
        Assert.True(hero.Auras.HasAura(Vigour.SpiritOfHeroismBuff, ctx.CurrentTime));
    }

    [Fact]
    public void Lightshapers_Ward_Takes_20_Percent_Off_The_Members_Damage()
    {
        var (ctx, hero, _) = Fight();
        hero.Abilities.OfType<LightshapersWard>().Single().Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(0.8, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Levitate_Gives_40_Percent_Avoidance_For_5_Seconds()
    {
        var (ctx, hero, _) = Fight();
        Assert.Equal(0, ctx.MemberStat(ctx.HeroMember, StatType.Avoidance), 9);
        hero.Levitate.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(0.4, ctx.MemberStat(ctx.HeroMember, StatType.Avoidance), 9);
        Assert.Equal(1440 - 18, hero.ManaHeld, 6);
        RunTo(ctx, 5.1);
        Assert.Equal(0, ctx.MemberStat(ctx.HeroMember, StatType.Avoidance), 9);
    }

    [Fact]
    public void Runic_Proliferation_Gives_3_Runes()
    {
        var (ctx, hero, _) = Fight();
        hero.RunicProliferation.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(6, hero.RunesHeld, 6);
        Assert.True(hero.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime));
        Assert.Equal(1.2, RunicProliferation.RuneAbilityEnhancement, 9);
    }

    [Fact]
    public void Dawnflare_And_Soulbrand_Deal_Their_Coefficients()
    {
        var (ctx, hero, _) = Fight();
        var hits = Hits(hero);
        hero.Dawnflare.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(3.2, hero.RunesHeld, 6);
        hero.Soulbrand.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 30);
        var dawnflare = PerCoefficient(hits, Dawnflare.AbilityId, 3.795);
        Assert.Equal(dawnflare, PerCoefficient(hits, Soulbrand.RemnantLogId, 3 * 3.019), 6);
        Assert.Equal(dawnflare, PerCoefficient(hits, Soulbrand.DotLogId, 3.019), 6);
        Assert.Equal(8, hits.Count(h => h.Id == Soulbrand.DotLogId));
    }

    [Fact]
    public void Radiant_Soul_Raises_The_Runes_And_The_Echo()
    {
        var (ctx, hero, _) = Fight(RadiantSoul.TalentId);
        var heals = Heals(hero);
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 0.01);
        var rune = 8.971 * Int(hero) * 1.25;
        Assert.Equal(rune, heals.Single(h => h.Id == RuneOfRenewal.AbilityId).Raw, 6);
        hero.GreaterHeal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 0.02);
        Assert.Equal(16.524 * Int(hero) * 0.4375, heals.Single(h => h.Id == RuneOfRenewal.EchoLogId).Raw, 6);
        hero.LuminousBarrier.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(12.128 * Int(hero), ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
        var (enlightenedCtx, enlightened, _) = Fight(EnlightenedSoul.TalentId);
        enlightened.LuminousBarrier.Execute(enlightenedCtx, enlightenedCtx.ActiveEnemies[0]);
        Assert.Equal(12.128 * Int(enlightened) * 1.25, enlightenedCtx.HeroMember.AbsorbAmount(enlightenedCtx.CurrentTime), 6);
    }

    [Fact]
    public void Greater_Renewal_Doubles_A_Rune_On_A_Renewed_Member()
    {
        var (ctx, hero, _) = Fight(GreaterRenewal.TalentId);
        var heals = Heals(hero);
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        var runes = heals.Where(h => h.Id == RuneOfRenewal.AbilityId).ToList();
        Assert.Equal(2.0, runes[1].Raw / runes[0].Raw, 9);
    }

    [Fact]
    public void Sacred_Barrier_Gives_Luminous_Barrier_2_Charges()
    {
        var (ctx, hero, _) = Fight(SacredBarrier.TalentId);
        hero.LuminousBarrier.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.True(hero.LuminousBarrier.IsReady(ctx.CurrentTime));
    }

    [Fact]
    public void Shining_Blast_Echoes_Radiant_Blast_Four_Times_As_Much()
    {
        var (ctx, hero, _) = Fight(ShiningBlast.TalentId);
        var heals = Heals(hero);
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 0.01);
        heals.Clear();
        hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 0.02);
        var blast = heals.Single(h => h.Id == RadiantBlast.AbilityId && h.Member == ctx.HeroMember);
        var echo = heals.Single(h => h.Id == RuneOfRenewal.EchoLogId);
        Assert.Equal(blast.Raw * 0.35 * 4, echo.Raw, 6);
    }

    [Fact]
    public void Runic_Revelations_Lengthens_The_Rune_By_25_Percent()
    {
        var (_, plain, _) = Fight();
        var (_, longer, _) = Fight(RunicRevelations.TalentId);
        Assert.Equal(plain.RuneOfRenewal.DurationSeconds * 1.25, longer.RuneOfRenewal.DurationSeconds, 9);
    }

    [Fact]
    public void Enlightened_Soul_Extends_The_Runes_By_3_Seconds_On_Radiant_Blast()
    {
        var (ctx, hero, _) = Fight(EnlightenedSoul.TalentId);
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 5);
        var before = hero.RuneOfRenewal.RuneRemains(ctx.HeroMember, ctx.CurrentTime);
        hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(Math.Min(before + 3, hero.RuneOfRenewal.DurationSeconds), hero.RuneOfRenewal.RuneRemains(ctx.HeroMember, ctx.CurrentTime), 6);
    }

    [Fact]
    public void Expansive_Mind_Adds_20_Percent_Spirit()
    {
        var (ctx, hero, _) = Fight(ExpansiveMind.TalentId);
        var before = hero.SpiritPercent(ctx.CurrentTime);
        hero.Auras.Apply(ExpansiveMind.Buff, ctx.CurrentTime);
        Assert.Equal(before + 0.2, hero.SpiritPercent(ctx.CurrentTime), 9);
        Assert.Equal(12, ExpansiveMind.Buff.Duration.TotalSeconds, 9);
    }

    [Fact]
    public void Ruptured_Soul_Takes_Every_Tick_Left_Of_A_Brand()
    {
        var (ctx, hero, _) = Fight(RupturedSoul.TalentId, RunicRevelations.TalentId);
        var other = ctx.AddEnemy(2, 1, "Other", maxHealth: 100_000_000);
        var hits = Hits(hero);
        var branded = ctx.ActiveEnemies[0];
        hero.Soulbrand.Execute(ctx, branded);
        var runes = hero.RunesHeld;
        ctx.RemoveEnemy(branded, defeated: true, died: true);
        var ticks = 10 * (1 + hero.GetHaste(ctx.CurrentTime));
        Assert.Equal(runes + 0.5 * ticks * 0.0375, hero.RunesHeld, 5);
        var tick = 3.019 * PerCoefficient(hits, Soulbrand.RemnantLogId, 3 * 3.019);
        var explosion = hits.Single(h => h.Id == RupturedSoul.TalentId);
        Assert.Equal(0.16 * ticks * tick, explosion.Amount, 1e-4 * explosion.Amount);
        Assert.DoesNotContain(branded, ctx.ActiveEnemies);
        Assert.Contains(other, ctx.ActiveEnemies);
    }

    [Fact]
    public void Dawn_Strider_Heals_For_The_Orbs_Own_Runes_And_Each_Rune_While_It_Is_Out()
    {
        var (ctx, hero, _) = Fight(DawnStrider.TalentId);
        hero.GainRunes(3, ctx);
        var heals = Heals(hero);
        hero.DawnbreakerOrb.Execute(ctx, ctx.ActiveEnemies[0]);
        var free = heals.Where(h => h.Id == GreaterHeal.AbilityId).ToList();
        Assert.Equal(2, free.Count);
        Assert.All(free, h => Assert.Equal(16.524 * Int(hero) * 0.25, h.Raw, 6));
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(3, heals.Count(h => h.Id == GreaterHeal.AbilityId));
        RunTo(ctx, 8);
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(3, heals.Count(h => h.Id == GreaterHeal.AbilityId));
    }

    [Fact]
    public void Enlightened_Soul_Extends_Luminous_Barrier_By_3_Seconds_Up_To_12()
    {
        var (ctx, hero, _) = Fight(EnlightenedSoul.TalentId);
        hero.LuminousBarrier.Execute(ctx, ctx.ActiveEnemies[0]);
        var absorb = ctx.HeroMember.Absorbs.Single(a => a.EffectId == LuminousBarrier.AbsorbEffectId);
        RunTo(ctx, 5);
        hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(15, absorb.EndTime.TotalSeconds, 6);
        RunTo(ctx, 6);
        hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(18, absorb.EndTime.TotalSeconds, 6);
        RunTo(ctx, 15);
        Assert.True(absorb.IsActive(ctx.CurrentTime));
        Assert.False(hero.Auras.HasAura(LuminousBarrier.Residual, ctx.CurrentTime));
        RunTo(ctx, 18.1);
        Assert.True(hero.Auras.HasAura(LuminousBarrier.Residual, ctx.CurrentTime));
    }

    [Fact]
    public void Divine_Light_Stacks_To_4_Free_Circles_Of_Twice_The_Healing()
    {
        var (ctx, hero, _) = Fight(DivineLight.TalentId);
        for (var i = 0; i < 2; i++) hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(0, hero.Auras.GetStacks(DivineLight.Buff, ctx.CurrentTime));
        hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1, hero.Auras.GetStacks(DivineLight.Buff, ctx.CurrentTime));
        for (var i = 0; i < 12; i++) hero.RadiantBlast.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(4, hero.Auras.GetStacks(DivineLight.Buff, ctx.CurrentTime));
        var heals = Heals(hero);
        var mana = hero.ManaHeld;
        Assert.Equal(0, hero.CircleOfLight.ManaCostNow(ctx));
        hero.CircleOfLight.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(mana, hero.ManaHeld, 6);
        Assert.All(heals.Where(h => h.Id == CircleOfLight.AbilityId), h => Assert.Equal(11.466 * Int(hero) * 2, h.Raw, 6));
        Assert.Equal(3, hero.Auras.GetStacks(DivineLight.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void Master_Of_Triage_Casts_A_Free_Greater_Heal_Of_20_Percent_For_Each_Rune_Made()
    {
        var (ctx, hero, _) = Fight(MasterOfTriage.TalentId);
        var heals = Heals(hero);
        hero.GainRunes(0.5, ctx);
        Assert.DoesNotContain(heals, h => h.Id == GreaterHeal.AbilityId);
        hero.GainRunes(1.5, ctx);
        var free = heals.Where(h => h.Id == GreaterHeal.AbilityId).ToList();
        Assert.Equal(2, free.Count);
        Assert.All(free, h => Assert.Equal(16.524 * Int(hero) * 0.2, h.Raw, 6));
    }

    [Fact]
    public void Enduring_Light_Heals_Half_Of_Each_Circle_Heal_Over_12_Seconds()
    {
        var (ctx, hero, _) = Fight(EnduringLight.TalentId);
        var heals = Heals(hero);
        hero.CircleOfLight.Execute(ctx, ctx.ActiveEnemies[0]);
        var circle = heals.Where(h => h.Id == CircleOfLight.AbilityId).ToList();
        RunTo(ctx, 12.1);
        foreach (var heal in circle)
        {
            var ticks = heals.Where(h => h.Member == heal.Member && h.Id == CircleOfLight.AbilityId && h.Time > 0).ToList();
            Assert.Equal(8, ticks.Count);
            Assert.All(ticks, t => Assert.Equal(heal.Raw * 0.5 / 8, t.Raw, 6));
        }
    }

    [Fact]
    public void Alacritous_Healing_Takes_Half_A_Second_Off_Greater_Heal_And_Adds_20_Percent_Crit()
    {
        var (_, hero, _) = Fight(AlacritousHealing.TalentId);
        Assert.Equal(1.5, hero.GreaterHeal.GetAdjustedCastTime().TotalSeconds, 9);
        Assert.Equal(0.2, hero.GreaterHeal.CritChanceBonus, 9);
    }

    [Fact]
    public void Grand_Proliferation_Casts_The_Runes_Instantly_On_4_Members_At_120_Percent()
    {
        var (ctx, hero, _) = Fight(GrandProliferation.TalentId);
        hero.RunicProliferation.Execute(ctx, ctx.ActiveEnemies[0]);
        var heals = Heals(hero);
        Assert.Equal(0, hero.RuneOfRenewal.GetAdjustedCastTime(ctx.CurrentTime).TotalSeconds, 9);
        Assert.Equal(2, hero.RuneOfRenewal.RuneCostNow(ctx));
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        var runes = heals.Where(h => h.Id == RuneOfRenewal.AbilityId).ToList();
        Assert.Equal(4, runes.Count);
        Assert.All(runes, h => Assert.Equal(8.971 * Int(hero) * 1.2, h.Raw, 6));
        Assert.Equal(6 - 2, hero.RunesHeld, 6);
    }

    [Fact]
    public void Ascending_Avatar_Grants_Avatar_Of_Light_For_5_Seconds_On_Levitate()
    {
        var (ctx, hero, _) = Fight(AscendingAvatar.TalentId);
        hero.Levitate.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.True(hero.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime));
        RunTo(ctx, 4.9);
        Assert.True(hero.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime));
        RunTo(ctx, 5.1);
        Assert.False(hero.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void Beacon_In_The_Dark_Resets_Radiant_Blast_And_Gives_The_Next_50_Percent_Crit()
    {
        var (ctx, hero, _) = Fight(BeaconInTheDark.TalentId);
        var procs = new ForcedProcs(ctx.Outcomes, key => key == BeaconInTheDark.ProcKey ? true : null);
        ctx.Outcomes = procs;
        hero.Dawnflare.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal([0.15], procs.ChancesOf(BeaconInTheDark.ProcKey));
        Assert.True(hero.Auras.HasAura(BeaconInTheDark.Buff, ctx.CurrentTime));
        ctx.BeginCast(hero, hero.RadiantBlast, ctx.ActiveEnemies[0]);
        Assert.Equal(2, procs.ChancesOf(BeaconInTheDark.ProcKey).Count);
        Assert.Equal(0, hero.GetCooldownRemains(hero.RadiantBlast, ctx.CurrentTime), 9);
        Assert.Equal(0.5, BeaconInTheDark.Constants.CritChanceOverride, 9);
    }

    [Fact]
    public void Ceremony_Of_Light_Takes_10_Percent_Off_The_Circles_Members()
    {
        var (ctx, hero, _) = Fight(CeremonyOfLight.TalentId);
        var heals = Heals(hero);
        hero.CircleOfLight.Execute(ctx, ctx.ActiveEnemies[0]);
        var member = heals.First(h => h.Id == CircleOfLight.AbilityId).Member;
        Assert.Equal(0.9, ctx.MemberStat(member, StatType.IncomingDamageMultiplier), 9);
        RunTo(ctx, 5.2);
        Assert.Contains(heals, h => h.Id == CircleOfLight.AbilityId && h.Time > 4.9 && Math.Abs(h.Raw - 11.466 * Int(hero) * 0.5) < 1e-6);
    }

    [Fact]
    public void Meticulous_Runesmith_Shields_The_Orbs_Members_Up_To_9_Intellect_Times_One_Plus_Expertise()
    {
        var (ctx, hero, _) = Fight(MeticulousRunesmith.TalentId);
        hero.DawnbreakerOrb.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 8);
        Assert.Equal(9 * Int(hero) * (1 + hero.Expertise(ctx.CurrentTime)), MeticulousRunesmith.MaxAbsorb(hero, ctx.CurrentTime), 6);
        Assert.All(ctx.Party, m => Assert.InRange(m.AbsorbAmount(ctx.CurrentTime), 0, MeticulousRunesmith.MaxAbsorb(hero, ctx.CurrentTime) + 1e-6));
        Assert.Contains(ctx.Party, m => m.AbsorbAmount(ctx.CurrentTime) > 0);
    }

    [Fact]
    public void Lights_Reverence_Raises_The_Orb_25_Percent_And_Turns_It_Back()
    {
        var (_, plain, _) = Fight();
        var (_, reverent, _) = Fight([], [5899]);
        Assert.Equal(5.0, plain.DawnbreakerOrb.LifetimeSeconds, 9);
        Assert.Equal(7.25, reverent.DawnbreakerOrb.LifetimeSeconds, 9);
        Assert.True(reverent.DawnbreakerOrb.ReturnPass);
        Assert.Equal(1.25, LightsReverence.Constants.PingPongPassiveDamageAndHealScaler, 9);
    }

    [Fact]
    public void Remove_Magic_Spends_82_Mana_And_Restore_Mana_Restores_40_Percent()
    {
        var (ctx, hero, _) = Fight();
        hero.Abilities.OfType<RemoveMagic>().Single().Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1440 - 82, hero.ManaHeld, 6);
        Assert.Equal(6, hero.GetCooldownRemains(hero.GetAbility(RemoveMagic.AbilityName)!, ctx.CurrentTime), 3);
        hero.SpendMana(800, ctx);
        var potion = new FellowshipSim.Core.Customization.CommonAbilities.RestoreMana(hero);
        Assert.True(potion.CanCast(ctx));
        potion.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1440 - 82 - 800 + 576, hero.ManaHeld, 6);
    }

    [Fact]
    public void Harmonizing_Refractions_Spends_A_Stack_On_The_Next_Rune_Spender_At_150_Percent()
    {
        var (ctx, hero, _) = Fight([], [5898]);
        hero.Auras.Apply(HarmonizingRefractions.Buff, ctx.CurrentTime, stacks: 2);
        hero.LuminousBarrier.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(12.128 * Int(hero) * 1.5, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
        Assert.Equal(1, hero.Auras.GetStacks(HarmonizingRefractions.Buff, ctx.CurrentTime));
        hero.GreaterHeal.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1, hero.Auras.GetStacks(HarmonizingRefractions.Buff, ctx.CurrentTime));
        Assert.Equal(18, HarmonizingRefractions.Buff.Duration.TotalSeconds, 9);
        Assert.Equal(3, HarmonizingRefractions.Buff.MaxStacks);
    }

    [Fact]
    public void Resplendent_Dawn_Raises_Dawnflare_Heals_The_Runes_And_Shortens_Its_Cast()
    {
        var (ctx, hero, _) = Fight([], [5900]);
        var (plainCtx, plain, _) = Fight();
        var heals = Heals(hero);
        var hits = Hits(hero);
        var plainHits = Hits(plain);
        var maxBefore = ctx.HeroMember.Health.Max;
        hero.RuneOfRenewal.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(maxBefore * 1.05, ctx.HeroMember.Health.Max, 6);
        heals.Clear();
        hero.Dawnflare.Execute(ctx, ctx.ActiveEnemies[0]);
        plain.Dawnflare.Execute(plainCtx, plainCtx.ActiveEnemies[0]);
        var hit = hits.Single(h => h.Id == Dawnflare.AbilityId);
        var plainHit = plainHits.Single(h => h.Id == Dawnflare.AbilityId);
        Assert.True(hit.Crit == plainHit.Crit, $"{hit} {plainHit}");
        Assert.Equal(1.5, hit.Amount / Int(hero) / (plainHit.Amount / Int(plain)), 6);
        var heal = heals.Single(h => h.Id == Dawnflare.AbilityId);
        Assert.Equal(ctx.HeroMember, heal.Member);
        Assert.Equal(hit.Amount * 0.5, heal.Raw, 6);
        for (var i = 0; i < 6; i++) hero.Dawnflare.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1.0, hero.Dawnflare.GetAdjustedCastTime(ctx.CurrentTime).TotalSeconds, 6);
        Assert.Equal(1.5, plain.Dawnflare.GetAdjustedCastTime(plainCtx.CurrentTime).TotalSeconds, 6);
    }
}
