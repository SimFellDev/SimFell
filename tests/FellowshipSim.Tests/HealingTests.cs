using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.CommonAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Heroes.Xavian.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class HealingTests
{
    private sealed class TestHeal(Hero owner) : Ability(owner, 1, "Test Heal")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    private readonly record struct FightSetup(SimulationContext Ctx, ScriptedHeals Script, TestHeal Heal, PartyMember Tank);

    private readonly record struct HealEvent(HealingDone Done, Ability? Ability, PartyMember Target);

    private readonly record struct HealingTakenEvent(PartyMember Member, HealingDone Done, Hero Source, Ability? Ability);

    private readonly record struct AbsorbAppliedEvent(Absorb Shield, PartyMember Member);

    private readonly record struct AbsorbedEvent(Absorb Shield, PartyMember Member, double Amount);

    private readonly record struct HitLook(string Name, double Time, double Amount, bool Crit);

    private readonly record struct CastLook(string Name, double Time);

    private static FightSetup Fight(bool crit = false)
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 })) { Deaths = true };
        ctx.MakeParty([new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700)]);
        var script = new ScriptedHeals(ctx.Outcomes) { Outcome = new HealOutcome(crit, 1.0) };
        ctx.Outcomes = script;
        ctx.AddEnemy(1, 1, "Enemy");
        return new FightSetup(ctx, script, new TestHeal(ctx.Player), ctx.Party[1]);
    }

    private static void Give(Actor actor, params StatModifier[] modifiers) =>
        actor.Auras.Apply(AuraDef.Internal("Test " + string.Join(",", modifiers.Select(m => m.Type)), 0, 1, modifiers), SimTime.Zero);

    [Fact]
    public void A_Heal_Is_Its_Coefficient_Times_Strength_And_Expertise()
    {
        var (ctx, script, heal, _) = Fight();
        var hero = ctx.HeroMember;
        hero.Health.Lose(30000, ctx);

        Assert.Equal(300, ctx.Player.PrimaryAttribute(SimTime.Zero));
        Assert.Equal(0, ctx.Player.Expertise(SimTime.Zero));
        var done = heal.Heal(ctx, hero, 7.52);
        Assert.Equal(2256, done.Amount, 6);
        Assert.Equal(0, done.Overheal);
        Assert.False(done.IsCrit);
        Assert.False(done.IsPeriodic);

        Give(ctx.Player, StatModifier.Add(StatType.Expertise, 0.2));
        Assert.Equal(2707.2, heal.Heal(ctx, hero, 7.52).Amount, 6);
        Give(ctx.Player, StatModifier.More(StatType.HealScale, 1.1));
        Assert.Equal(2977.92, heal.Heal(ctx, hero, 7.52).Amount, 6);
        Give(ctx.Player, StatModifier.More(StatType.IncomingHealMultiplier, 0.5));
        Assert.Equal(1488.96, heal.Heal(ctx, hero, 7.52).Amount, 6);

        Assert.Equal(4, script.Requests.Count);
        Assert.All(script.Requests, r =>
        {
            Assert.Equal(0.05, r.CritChance);
            Assert.Equal(0.2, r.Spread);
            Assert.True(r.CanCrit);
            Assert.Equal(1, r.AbilityId);
        });
    }

    [Fact]
    public void A_Crit_Heal_Is_Twice_The_Heal()
    {
        var (ctx, _, heal, _) = Fight(crit: true);
        ctx.HeroMember.Health.Lose(30000, ctx);

        var done = heal.Heal(ctx, ctx.HeroMember, 7.52);
        Assert.Equal(4512, done.Amount, 6);
        Assert.True(done.IsCrit);
    }

    [Fact]
    public void A_Spread_Multiplies_The_Heal()
    {
        var (ctx, script, heal, _) = Fight();
        ctx.HeroMember.Health.Lose(30000, ctx);
        script.Outcome = new HealOutcome(false, 0.9);

        Assert.Equal(2030.4, heal.Heal(ctx, ctx.HeroMember, 7.52).Amount, 6);
    }

    [Fact]
    public void A_Heal_At_Full_Health_Is_Overhealing()
    {
        var (ctx, _, heal, _) = Fight();

        var done = heal.Heal(ctx, ctx.HeroMember, 7.52);
        Assert.Equal(0, done.Amount);
        Assert.Equal(2256, done.Overheal, 6);
        Assert.Equal(2256, done.Raw, 6);
    }

    [Fact]
    public void A_Heal_Past_The_Missing_Health_Is_Overhealing_For_The_Rest()
    {
        var (ctx, _, heal, _) = Fight();
        var hero = ctx.HeroMember;
        hero.Health.Lose(1000, ctx);

        var done = heal.Heal(ctx, hero, 7.52);
        Assert.Equal(1000, done.Amount, 6);
        Assert.Equal(1256, done.Overheal, 6);
        Assert.Equal(hero.Health.Max, hero.Health.Current);
    }

    [Fact]
    public void A_Heal_On_A_Dead_Member_Restores_Nothing_And_Rolls_Nothing()
    {
        var (ctx, script, heal, tank) = Fight();
        var events = 0;
        ctx.Player.OnHealingDone += (_, _, _, _) => events++;
        tank.HealingTaken += (_, _, _, _, _) => events++;
        tank.Health.Lose(tank.Health.Max + 1, ctx);
        Assert.True(tank.Health.IsDead);

        Assert.Equal(default, heal.Heal(ctx, tank, 7.52));
        Assert.Equal(0, tank.Health.Current);
        Assert.Empty(script.Requests);
        Assert.Equal(0, events);
    }

    [Fact]
    public void A_Heal_Rolls_On_The_Party_Dice_Alone()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 }));
        var heal = new TestHeal(ctx.Player);
        var reference = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 }));

        var amounts = new List<double>();
        for (var i = 0; i < 2000; i++)
        {
            var done = heal.Heal(ctx, ctx.HeroMember, 7.52);
            amounts.Add(done.Raw / (done.IsCrit ? 2 : 1));
        }

        Assert.Equal(reference.Rng.NextDouble(), ctx.Rng.NextDouble());
        Assert.NotEqual(reference.PartyRng.NextDouble(), ctx.PartyRng.NextDouble());
        Assert.InRange(amounts.Min(), 2256 * 0.9, 2256 * 0.91);
        Assert.InRange(amounts.Max(), 2256 * 1.09, 2256 * 1.1);
    }

    [Fact]
    public void A_Health_Share_Heal_Has_No_Crit_And_No_Spread()
    {
        var (ctx, script, heal, tank) = Fight(crit: true);
        tank.Health.Lose(30000, ctx);

        var done = heal.HealHealthShare(ctx, tank, 0.4);
        Assert.Equal(0.4 * tank.Health.Max, done.Amount, 6);
        Assert.False(script.Requests.Single().CanCrit);
        Assert.Equal(0, script.Requests.Single().Spread);
    }

    [Fact]
    public void A_Heal_Of_An_Amount_Heals_That_Amount()
    {
        var (ctx, _, heal, tank) = Fight(crit: true);
        tank.Health.Lose(30000, ctx);
        Give(tank.Actor, StatModifier.More(StatType.IncomingHealMultiplier, 0.8));

        Assert.Equal(1200, heal.HealAmount(ctx, tank, 1500).Amount, 6);
    }

    private sealed class EffectHeal : Ability
    {
        public EffectHeal(Hero owner) : base(owner, 1060, "Effect Heal") => HealLogId = LogIds.Effect(1445);
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    [Fact]
    public void A_Heal_Asks_The_Log_By_Its_Heal_Log_Id()
    {
        var (ctx, script, heal, tank) = Fight();
        tank.Health.Lose(30000, ctx);
        var effect = new EffectHeal(ctx.Player);
        Assert.Equal(1, heal.HealLogId);
        Assert.Equal(1001445, effect.HealLogId);

        heal.Heal(ctx, tank, 1.0);
        effect.Heal(ctx, tank, 1.0);
        effect.HealAmount(ctx, tank, 100);
        effect.HealHealthShare(ctx, tank, 0.01);
        effect.Heal(ctx, tank, 1.0, logId: 1001448);
        effect.HealAmount(ctx, tank, 100, logId: 1061);
        effect.BeginPeriodicHeal(ctx, tank, 1.0, 2.0, 1.0, logId: 1001448);
        ctx.Schedule(SimTime.FromSeconds(3), _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(3));

        Assert.Equal([1, 1001445, 1001445, 1001445, 1001448, 1061, 1001448, 1001448], script.Requests.Select(r => r.AbilityId));
    }

    [Fact]
    public void A_Members_Aura_Of_Healing_Taken_Multiplies_Each_Heal_While_It_Is_Up()
    {
        var (ctx, _, heal, tank) = Fight();
        tank.Health.Lose(30000, ctx);
        var haven = AuraDef.Effect("Test Haven", 2269, 15.0, modifiers: StatModifier.More(StatType.IncomingHealMultiplier, 1.4));
        tank.Actor.Auras.Apply(haven, ctx.CurrentTime);
        Assert.Equal(1400, heal.HealAmount(ctx, tank, 1000).Amount, 6);
        Assert.Equal(2256 * 1.4, heal.Heal(ctx, tank, 7.52).Amount, 6);
        Give(tank.Actor, StatModifier.More(StatType.IncomingHealMultiplier, 0.5));
        Assert.Equal(700, heal.HealAmount(ctx, tank, 1000).Amount, 6);
        ctx.Schedule(SimTime.FromSeconds(15.1), _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(15.1));
        Assert.Equal(SimTime.FromSeconds(15.1), ctx.CurrentTime);
        Assert.False(tank.Actor.Auras.HasAura(haven, ctx.CurrentTime));
        Assert.Equal(500, heal.HealAmount(ctx, tank, 1000).Amount, 6);
    }

    [Theory]
    [InlineData(10.0, 0.0, 5, 1.0)]
    [InlineData(9.0, 0.0, 5, 0.5)]
    [InlineData(10.0, 0.25, 7, 0.25)]
    [InlineData(9.0, 0.25, 6, 0.625)]
    public void A_Periodic_Heal_Ticks_At_The_Hasted_Period_With_A_Partial_Last_Tick(double seconds, double haste, int ticks, double last)
    {
        var (ctx, _, heal, tank) = Fight();
        Give(ctx.Player, StatModifier.Add(StatType.Haste, haste));
        tank.Health.Lose(40000, ctx);
        var done = new List<HealingDone>();
        ctx.Player.OnHealingDone += (h, _, _, _) => done.Add(h);

        var effect = heal.BeginPeriodicHeal(ctx, tank, 1.0, seconds, 2.0);
        ctx.RunUntil(SimTime.FromSeconds(20));

        Assert.False(effect.IsActive);
        Assert.Equal(ticks, done.Count);
        Assert.All(done, h => Assert.True(h.IsPeriodic));
        Assert.All(done.Take(ticks - 1), h => Assert.Equal(300, h.Amount, 6));
        Assert.Equal(300 * last, done[^1].Amount, 6);
    }

    [Fact]
    public void An_Absorb_Is_Its_Amount_Times_The_Members_Incoming_Absorption_Multiplier()
    {
        var (ctx, _, _, tank) = Fight();
        Give(tank.Actor, StatModifier.More(StatType.IncomingAbsorptionMultiplier, 0.9));

        var absorb = ctx.ApplyAbsorb(tank, ctx.Player, 2551, 1000, 8, 1.0)!;
        Assert.Equal(900, absorb.Amount, 6);
        Assert.Equal(SimTime.FromSeconds(8), absorb.EndTime);
        Assert.Equal(900, tank.AbsorbAmount(SimTime.Zero), 6);
    }

    [Fact]
    public void A_New_Absorb_Of_An_Effect_From_A_Caster_Replaces_The_Old()
    {
        var (ctx, _, _, tank) = Fight();

        ctx.ApplyAbsorb(tank, ctx.Player, 2551, 1000, 8, 1.0);
        ctx.ApplyAbsorb(tank, ctx.Player, 2551, 400, 8, 1.0);
        Assert.Equal(400, tank.AbsorbAmount(SimTime.Zero), 6);
        Assert.Single(tank.Absorbs);
        ctx.ApplyAbsorb(tank, ctx.Player, 996, 300, 12, 0.5);
        Assert.Equal(700, tank.AbsorbAmount(SimTime.Zero), 6);
        Assert.Equal(2, tank.Absorbs.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void N_Absorbs_Split_A_Hit_Equally(int absorbCount)
    {
        var (ctx, _, _, tank) = Fight();
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        var parts = new List<double>();
        ctx.Player.OnAbsorbed += (_, _, amount, _) => parts.Add(amount);
        var absorbs = Enumerable.Range(0, absorbCount).Select(i => ctx.ApplyAbsorb(tank, ctx.Player, 990 + i, 1000, 12, 0.5)!).ToList();
        var taken = ctx.DealDamageTo(tank, new IncomingHit(ctx.AllEnemies[0], 1, "Attack", 600, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(600, taken.Absorbed, 6);
        Assert.Equal(0, taken.Amount, 6);
        Assert.All(absorbs, a => Assert.Equal(1000 - 300.0 / absorbCount, a.Amount, 6));
        Assert.All(parts, d => Assert.Equal(600.0 / absorbCount, d, 6));
        Assert.Equal(absorbCount, parts.Count);
    }

    [Fact]
    public void An_Absorb_That_Runs_Out_Passes_The_Rest_To_The_Absorbs_Left()
    {
        var (ctx, _, _, tank) = Fight();
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        var small = ctx.ApplyAbsorb(tank, ctx.Player, 990, 100, 12, 0.5)!;
        var large = ctx.ApplyAbsorb(tank, ctx.Player, 991, 1000, 12, 0.5)!;
        var middle = ctx.ApplyAbsorb(tank, ctx.Player, 992, 400, 12, 0.5)!;
        var taken = ctx.DealDamageTo(tank, new IncomingHit(ctx.AllEnemies[0], 1, "Attack", 1500, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(1500, taken.Absorbed, 6);
        Assert.Equal(0, taken.Amount, 6);
        Assert.Equal(0, small.Amount, 6);
        Assert.Equal(1000 - 325, large.Amount, 6);
        Assert.Equal(400 - 325, middle.Amount, 6);
        taken = ctx.DealDamageTo(tank, new IncomingHit(ctx.AllEnemies[0], 1, "Attack", 2000, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(1500, taken.Absorbed, 6);
        Assert.Equal(500, taken.Amount, 6);
        Assert.Empty(tank.Absorbs);
    }

    [Fact]
    public void An_Absorb_With_Scaler_0_5_Loses_Half_Of_What_It_Takes()
    {
        var (ctx, _, _, tank) = Fight();
        var script = new ScriptedIncomingHits(ctx.Outcomes);
        ctx.Outcomes = script;
        var enemy = ctx.AllEnemies[0];

        var absorb = ctx.ApplyAbsorb(tank, ctx.Player, 996, 1000, 12, 0.5)!;
        var taken = ctx.DealDamageTo(tank, new IncomingHit(enemy, 1, "Attack", 600, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(600, taken.Absorbed, 6);
        Assert.Equal(0, taken.Amount, 6);
        Assert.Equal(700, absorb.Amount, 6);
        taken = ctx.DealDamageTo(tank, new IncomingHit(enemy, 1, "Attack", 1500, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(1400, taken.Absorbed, 6);
        Assert.Equal(100, taken.Amount, 6);
        Assert.Empty(tank.Absorbs);
    }

    [Fact]
    public void An_Absorbs_Crit_Roll_Halves_Its_Consumption()
    {
        var (ctx, _, _, tank) = Fight();
        var script = new ScriptedIncomingHits(ctx.Outcomes) { AbsorbCrit = true };
        ctx.Outcomes = script;
        var enemy = ctx.AllEnemies[0];

        var absorb = ctx.ApplyAbsorb(tank, ctx.Player, 996, 1000, 12, 0.5)!;
        var taken = ctx.DealDamageTo(tank, new IncomingHit(enemy, 1, "Attack", 600, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(600, taken.Absorbed, 6);
        Assert.Equal(850, absorb.Amount, 6);
        Assert.Equal(0.1 / 1.05, script.AbsorbCritChances.Single(), 12);
    }

    [Fact]
    public void An_Absorb_Ends_At_Its_Duration_With_Its_Unused_Amount()
    {
        var (ctx, _, _, tank) = Fight();
        var script = new ScriptedIncomingHits(ctx.Outcomes);
        ctx.Outcomes = script;
        var enemy = ctx.AllEnemies[0];

        ctx.ApplyAbsorb(tank, ctx.Player, 2551, 1000, 8, 1.0);
        ctx.RunUntil(SimTime.FromSeconds(7.9));
        Assert.Equal(1000, tank.AbsorbAmount(ctx.CurrentTime), 6);
        ctx.RunUntil(SimTime.FromSeconds(8));
        Assert.Equal(0, tank.AbsorbAmount(ctx.CurrentTime));
        var taken = ctx.DealDamageTo(tank, new IncomingHit(enemy, 1, "Attack", 500, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(0, taken.Absorbed);
        Assert.Equal(500, taken.Amount, 6);
        Assert.Empty(tank.Absorbs);
    }

    [Fact]
    public void A_Dead_Member_Takes_No_Absorb()
    {
        var (ctx, _, _, tank) = Fight();
        tank.Health.Lose(tank.Health.Max + 1, ctx);

        Assert.Null(ctx.ApplyAbsorb(tank, ctx.Player, 2551, 1000, 8, 1.0));
        Assert.Empty(tank.Absorbs);
    }

    [Fact]
    public void Each_Event_Has_Its_Values()
    {
        var (ctx, _, heal, tank) = Fight();
        var script = new ScriptedIncomingHits(ctx.Outcomes);
        ctx.Outcomes = script;
        var enemy = ctx.AllEnemies[0];
        tank.Health.Lose(1000, ctx);

        var healed = new List<HealEvent>();
        var taken = new List<HealingTakenEvent>();
        var applied = new List<AbsorbAppliedEvent>();
        var absorbed = new List<AbsorbedEvent>();
        ctx.Player.OnHealingDone += (h, a, m, _) => healed.Add(new HealEvent(h, a, m));
        tank.HealingTaken += (m, h, s, a, _) => taken.Add(new HealingTakenEvent(m, h, s, a));
        ctx.Player.OnAbsorbApplied += (a, m, _) => applied.Add(new AbsorbAppliedEvent(a, m));
        ctx.Player.OnAbsorbed += (a, m, x, _) => absorbed.Add(new AbsorbedEvent(a, m, x));

        var done = heal.Heal(ctx, tank, 7.52);
        Assert.Equal(new HealEvent(new HealingDone(1000, 1256, false, false), heal, tank), healed.Single() with { Done = healed.Single().Done with { Overheal = Math.Round(healed.Single().Done.Overheal, 6) } });
        Assert.Equal(new HealingTakenEvent(tank, done, ctx.Player, heal), taken.Single());

        var shield = ctx.ApplyAbsorb(tank, ctx.Player, 2551, 1000, 8, 1.0)!;
        Assert.Equal(new AbsorbAppliedEvent(shield, tank), applied.Single());
        Assert.Equal(1000, applied.Single().Shield.Amount);

        ctx.DealDamageTo(tank, new IncomingHit(enemy, 1, "Attack", 300, DamageSchool.Magic, TestFlags.NoRoll));
        Assert.Equal(new AbsorbedEvent(shield, tank, 300.0), absorbed.Single());
    }

    [Fact]
    public void A_Cast_With_A_Party_Member_Target_Has_That_Member()
    {
        var (ctx, _, _, tank) = Fight();
        var xavian = (Xavian)ctx.Player;
        xavian.ResetForIteration();
        var flare = xavian.GetAbility<BrilliantFlare>()!;
        Assert.Equal(AbilityTargetKind.LivingMember, flare.TargetKind);
        tank.Health.Lose(30000, ctx);
        var seen = new List<PartyMember?>();
        xavian.OnCastStarted += (_, _, _) => seen.Add(xavian.CastMember);
        xavian.OnCastCompleted += (_, _, _) => seen.Add(xavian.CastMember);
        var healed = new List<PartyMember>();
        xavian.OnHealingDone += (_, _, m, _) => healed.Add(m);

        Assert.True(ctx.BeginCast(xavian, flare, null, member: tank).Succeeded);
        Assert.Same(tank, xavian.CurrentCast!.Member);
        ctx.RunUntil(SimTime.FromSeconds(3));
        Assert.Equal([tank, tank], seen);
        Assert.Equal([tank], healed);
        Assert.Null(xavian.CastMember);

        ctx.RunUntil(SimTime.FromSeconds(10));
        Assert.True(ctx.BeginCast(xavian, flare, null).Succeeded);
        Assert.Same(ctx.HeroMember, xavian.CurrentCast!.Member);
        ctx.RunUntil(SimTime.FromSeconds(13));
        Assert.Same(ctx.HeroMember, healed[^1]);
    }

    [Fact]
    public void Brilliant_Flare_Heals_For_7_52_Strength()
    {
        var (ctx, _, _, tank) = Fight();
        var xavian = (Xavian)ctx.Player;
        xavian.ResetForIteration();
        tank.Health.Lose(30000, ctx);
        var healed = new List<HealingDone>();
        xavian.OnHealingDone += (h, _, _, _) => healed.Add(h);

        ctx.BeginCast(xavian, xavian.GetAbility<BrilliantFlare>()!, null, member: tank);
        ctx.RunUntil(SimTime.FromSeconds(3));

        Assert.Equal(2256, healed.Single().Amount, 6);
    }

    [Fact]
    public void Rejuvenate_Heals_The_Hero_For_40_Percent_Of_Max_Health()
    {
        var (ctx, _, _, _) = Fight();
        var rejuvenate = new Rejuvenate(ctx.Player);
        Assert.Equal(AbilityTargetKind.Hero, rejuvenate.TargetKind);
        var hero = ctx.HeroMember;
        hero.Health.Lose(0.5 * hero.Health.Max, ctx);

        ctx.BeginCast(ctx.Player, rejuvenate, null);

        Assert.Equal(0.9 * hero.Health.Max, hero.Health.Current, 6);
    }

    [Fact]
    public void Xavians_Damage_Rolls_Are_The_Same_With_And_Without_The_Heals_Rolls()
    {
        var list = DefaultActionLists.Read("Xavian", DefaultActionLists.DefaultName)!.Replace("actions=attack", "actions=attack\nactions+=/brilliant_flare");
        var actions = AplParser.ParseScript(list);
        var build = new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 };
        var heals = 0;

        RolledFight Run(bool scripted) => new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnHealingDone += (_, a, _, _) => { if (a is BrilliantFlare) heals++; };
            if (scripted)
            {
                hero.OnCastStarted += (_, _, _) =>
                {
                    var ctx = hero.SimContext!;
                    if (ctx.Outcomes is not ScriptedHeals) ctx.Outcomes = new ScriptedHeals(ctx.Outcomes);
                };
            }
            return hero;
        }, actions).RollFight(0, SimTime.FromSeconds(120));

        var rolled = Run(false);
        var rolledHeals = heals;
        var scripted = Run(true);

        Assert.True(rolledHeals > 0);
        Assert.NotEmpty(rolled.Hits);
        Assert.Equal(rolled.Hits.Select(h => new HitLook(h.Name, h.Time, h.Name == "Solaris" ? 0 : h.Amount, h.Crit)),
            scripted.Hits.Select(h => new HitLook(h.Name, h.Time, h.Name == "Solaris" ? 0 : h.Amount, h.Crit)));
        Assert.Equal(rolled.Casts.Select(c => new CastLook(c.Name, c.Time)), scripted.Casts.Select(c => new CastLook(c.Name, c.Time)));
    }
}
