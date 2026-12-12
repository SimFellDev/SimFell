using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests.Apl;

public class AplPartyTests
{
    private sealed class MemberCast : Ability
    {
        public MemberCast(Hero owner, string name, AbilityTargetKind kind) : base(owner, 9000 + name.Length, name) => TargetKind = kind;

        public List<PartyMember> Targets { get; } = [];

        public override void Execute(SimulationContext ctx, EnemyTarget target) => Targets.Add(CastTargetMember(ctx));
    }

    private readonly record struct PartyFight(SimulationContext Ctx, MemberCast Heal, MemberCast Raise);

    private static PartyFight Fight()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 });
        var heal = new MemberCast(hero, "Test Heal", AbilityTargetKind.LivingMember);
        var raise = new MemberCast(hero, "Test Raise", AbilityTargetKind.DeadMember);
        hero.Abilities.Add(heal);
        hero.Abilities.Add(raise);
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty(
        [
            new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700),
            new PartyMemberSpec("Leafy", Role.Healer, "Vigour", 500, 300),
            new PartyMemberSpec("Frosty", Role.Dps, "Rime", 400, 300),
        ]);
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        ctx.Player.CurrentTarget = ctx.AddEnemy(1, 1, "Enemy");
        return new PartyFight(ctx, heal, raise);
    }

    private const double XavianMaxHealth = 2556 + 600 * 73.173;

    private static PartyMember Member(SimulationContext ctx, string name) => ctx.Party.Single(m => m.Spec.Name == name);

    private static double Read(SimulationContext ctx, string text)
    {
        var expression = AplParser.ParseExpression(text);
        var interpreted = expression.EvaluateNumeric(ctx.Player, ctx);
        var bound = BoundExpression.Bind(expression, ctx.Player).EvaluateNumeric(ctx);
        Assert.Equal(interpreted, bound, 9);
        return bound;
    }

    private static DamageTaken Hit(SimulationContext ctx, PartyMember member, double amount) =>
        ctx.DealDamageTo(member, new IncomingHit(ctx.AllEnemies[0], 1, "Attack", amount, DamageSchool.Magic, EffectCalculationFlags.None));

    [Fact]
    public void Each_Health_And_Party_Value_Reads_The_Party()
    {
        var (ctx, _, _) = Fight();
        var hero = ctx.HeroMember;
        Assert.Equal(XavianMaxHealth, hero.Health.Max, 6);
        Assert.Equal(2556 + 600 * 76.9365, Member(ctx, "Tanky").Health.Max, 6);
        Assert.Equal(1692 + 500 * 52.158, Member(ctx, "Leafy").Health.Max, 6);
        Assert.Equal(1711 + 400 * 53.101, Member(ctx, "Frosty").Health.Max, 6);
        const double heroMax = XavianMaxHealth;

        hero.Health.Lose(0.25 * heroMax, ctx);
        Member(ctx, "Tanky").Health.Lose(0.5 * Member(ctx, "Tanky").Health.Max, ctx);
        Member(ctx, "Leafy").Health.Lose(0.1 * Member(ctx, "Leafy").Health.Max, ctx);
        Member(ctx, "Frosty").Health.Lose(Member(ctx, "Frosty").Health.Max + 1, ctx);
        ctx.ApplyAbsorb(hero, ctx.Player, 996, 1000, 12, 0.5);
        ctx.ApplyAbsorb(Member(ctx, "Tanky"), ctx.Player, 996, 400, 12, 0.5);

        Assert.Equal(0.75 * heroMax, Read(ctx, "health"), 6);
        Assert.Equal(heroMax, Read(ctx, "health.max"), 6);
        Assert.Equal(75, Read(ctx, "health.pct"), 6);
        Assert.Equal(0.25 * heroMax, Read(ctx, "health.deficit"), 6);
        Assert.Equal(1000, Read(ctx, "absorb"), 6);
        Assert.Equal(4, Read(ctx, "party.size"));
        Assert.Equal(3, Read(ctx, "party.alive"));
        Assert.Equal(1, Read(ctx, "party.dead"));
        Assert.Equal(50, Read(ctx, "party.health.pct.min"), 6);
        Assert.Equal((75 + 50 + 90) / 3.0, Read(ctx, "party.health.pct.avg"), 6);
        Assert.Equal(0, Read(ctx, "party.below.50"));
        Assert.Equal(1, Read(ctx, "party.below.51"));
        Assert.Equal(2, Read(ctx, "party.below.80"));
        Assert.Equal(3, Read(ctx, "party.below.100"));
        Assert.Equal(0.25 * heroMax + 0.5 * (2556 + 600 * 76.9365) + 0.1 * (1692 + 500 * 52.158), Read(ctx, "party.deficit"), 6);
        Assert.Equal(75, Read(ctx, "tank.health.pct"), 6);
        Assert.Equal(90, Read(ctx, "healer.health.pct"), 6);

        Assert.Equal(75, Read(ctx, "member.health.pct"), 6);
        Assert.Equal(1, Read(ctx, "member.is_hero"));
        Assert.Equal(1, Read(ctx, "member.role.tank"));
        ctx.AplMember = Member(ctx, "Tanky");
        Assert.Equal(50, Read(ctx, "member.health.pct"), 6);
        Assert.Equal(0.5 * (2556 + 600 * 76.9365), Read(ctx, "member.health.deficit"), 6);
        Assert.Equal(400, Read(ctx, "member.absorb"), 6);
        Assert.Equal(1, Read(ctx, "member.role.tank"));
        Assert.Equal(0, Read(ctx, "member.role.healer"));
        Assert.Equal(0, Read(ctx, "member.role.dps"));
        Assert.Equal(0, Read(ctx, "member.is_hero"));
        ctx.AplMember = Member(ctx, "Leafy");
        Assert.Equal(1, Read(ctx, "member.role.healer"));
        Assert.Equal(0, Read(ctx, "member.absorb"));
        ctx.AplMember = Member(ctx, "Frosty");
        Assert.Equal(1, Read(ctx, "member.role.dps"));
        Assert.Equal(0, Read(ctx, "member.health.pct"));
    }

    [Fact]
    public void Role_And_Party_Values_With_No_Living_Member_Of_Them()
    {
        var (ctx, _, _) = Fight();
        foreach (var member in ctx.Party.Skip(1)) member.Health.Lose(member.Health.Max + 1, ctx);
        ctx.Deaths = false;
        ctx.HeroMember.Health.Lose(0.4 * ctx.HeroMember.Health.Max, ctx);

        Assert.Equal(100, Read(ctx, "healer.health.pct"));
        Assert.Equal(60, Read(ctx, "tank.health.pct"), 6);
        Assert.Equal(60, Read(ctx, "party.health.pct.min"), 6);
        Assert.Equal(60, Read(ctx, "party.health.pct.avg"), 6);

        ctx.Deaths = true;
        ctx.Kill(ctx.HeroMember);
        Assert.Equal(100, Read(ctx, "tank.health.pct"));
        Assert.Equal(0, Read(ctx, "party.health.pct.min"));
        Assert.Equal(0, Read(ctx, "party.health.pct.avg"));
        Assert.Equal(0, Read(ctx, "party.alive"));
        Assert.Equal(4, Read(ctx, "party.dead"));
    }

    [Fact]
    public void A_Members_Buff_Reads_The_Aura_On_It()
    {
        var (ctx, _, _) = Fight();
        var tanky = Member(ctx, "Tanky");
        tanky.Actor.Auras.Apply(AuraDef.Internal("Test Ward", 8), SimTime.Zero);
        var expires = tanky.Actor.Auras.FindActive(AuraName.Of("test_ward"), SimTime.Zero)!.ExpiresAt;
        ctx.RunUntil(SimTime.FromSeconds(3));

        ctx.AplMember = tanky;
        Assert.Equal(1, Read(ctx, "member.buff.test_ward.up"));
        Assert.Equal((expires - SimTime.FromSeconds(3)).TotalSeconds, Read(ctx, "member.buff.test_ward.remains"), 6);
        var falls = BoundExpression.Bind(AplParser.ParseExpression("member.buff.test_ward.remains<2"), ctx.Player);
        Assert.Equal(expires.Milliseconds - 2000 + 1, falls.NextChange(ctx).Milliseconds);
        ctx.AplMember = null;
        Assert.Equal(0, Read(ctx, "member.buff.test_ward.up"));
    }

    [Fact]
    public void Incoming_Damage_Has_The_Hits_Of_The_Last_Seconds()
    {
        var (ctx, _, _) = Fight();
        var hero = ctx.HeroMember;
        var window = BoundExpression.Bind(AplParser.ParseExpression("incoming_damage_3s"), ctx.Player);

        ctx.RunUntil(SimTime.FromSeconds(1));
        Assert.Equal(0, Read(ctx, "incoming_damage_3s"));
        Assert.Equal(SimTime.Infinite, window.NextChange(ctx));
        Assert.Equal(1000, Hit(ctx, hero, 1000).Amount, 6);

        Assert.Equal(1000, Read(ctx, "incoming_damage_3s"), 6);
        Assert.Equal(100.0 * 1000 / hero.Health.Max, Read(ctx, "incoming_damage_3s.pct"), 9);
        Assert.Equal(SimTime.FromSeconds(4), window.NextChange(ctx));
        ctx.RunUntil(SimTime.FromSeconds(2));
        Assert.Equal(500, Hit(ctx, hero, 500).Amount, 6);
        Assert.Equal(1500, Read(ctx, "incoming_damage_3s"), 6);
        Assert.Equal(1500, Read(ctx, "incoming_damage_5s"), 6);
        Assert.Equal(500, Read(ctx, "incoming_damage_1s"), 6);
        ctx.RunUntil(SimTime.FromMilliseconds(3999));
        Assert.Equal(1500, Read(ctx, "incoming_damage_3s"), 6);

        ctx.RunUntil(SimTime.FromSeconds(4));
        Assert.Equal(500, Read(ctx, "incoming_damage_3s"), 6);
        Assert.Equal(SimTime.FromSeconds(5), window.NextChange(ctx));
        ctx.RunUntil(SimTime.FromSeconds(5));
        Assert.Equal(0, Read(ctx, "incoming_damage_3s"));
        Assert.Equal(1500, Read(ctx, "incoming_damage_5s"), 6);
        Assert.Equal(SimTime.Infinite, window.NextChange(ctx));
        Hit(ctx, Member(ctx, "Tanky"), 700);
        Assert.Equal(0, Read(ctx, "incoming_damage_3s"));
    }

    [Fact]
    public void Incoming_Hits_Has_The_Hits_Of_The_Last_Seconds_Before_Absorbs()
    {
        var (ctx, _, _) = Fight();
        var hero = ctx.HeroMember;
        var window = BoundExpression.Bind(AplParser.ParseExpression("incoming_hits_3s"), ctx.Player);
        ctx.RunUntil(SimTime.FromSeconds(1));
        ctx.ApplyAbsorb(hero, ctx.Player, 999901, 600, 30, 1.0, null);
        Assert.Equal(400, Hit(ctx, hero, 1000).Amount, 6);

        Assert.Equal(400, Read(ctx, "incoming_damage_3s"), 6);
        Assert.Equal(1000, Read(ctx, "incoming_hits_3s"), 6);
        Assert.Equal(100.0 * 1000 / hero.Health.Max, Read(ctx, "incoming_hits_3s.pct"), 9);
        Assert.Equal(SimTime.FromSeconds(4), window.NextChange(ctx));
        ctx.ApplyAbsorb(hero, ctx.Player, 999902, 500, 30, 1.0, null);
        Assert.Equal(0, Hit(ctx, hero, 500).Amount, 6);
        Assert.Equal(400, Read(ctx, "incoming_damage_3s"), 6);
        Assert.Equal(1500, Read(ctx, "incoming_hits_3s"), 6);
        ctx.RunUntil(SimTime.FromSeconds(4));
        Assert.Equal(0, Read(ctx, "incoming_hits_3s"));
        Assert.Equal(1500, Read(ctx, "incoming_hits_5s"), 6);
    }

    [Fact]
    public void Member_And_Tank_Incoming_Damage_Have_That_Members_Hits()
    {
        var (ctx, heal, _) = Fight();
        var tanky = Member(ctx, "Tanky");
        var tank = BoundExpression.Bind(AplParser.ParseExpression("tank.incoming_damage_3s"), ctx.Player);
        ctx.RunUntil(SimTime.FromSeconds(1));
        Assert.Equal(400, Hit(ctx, tanky, 400).Amount, 6);
        Hit(ctx, Member(ctx, "Frosty"), 200);

        Assert.Equal(0, Read(ctx, "tank.incoming_damage_3s"));
        ctx.Kill(ctx.HeroMember);
        Assert.Equal(400, Read(ctx, "tank.incoming_damage_3s"), 6);
        Assert.Equal(100.0 * 400 / tanky.Health.Max, Read(ctx, "tank.incoming_damage_3s.pct"), 9);
        ctx.ApplyAbsorb(tanky, ctx.Player, 999903, 300, 30, 1.0, null);
        Assert.Equal(700, Hit(ctx, tanky, 1000).Amount, 6);
        Assert.Equal(1100, Read(ctx, "tank.incoming_damage_3s"), 6);
        Assert.Equal(1400, Read(ctx, "tank.incoming_hits_3s"), 6);
        Assert.Equal(100.0 * 1400 / tanky.Health.Max, Read(ctx, "tank.incoming_hits_3s.pct"), 9);
        Assert.Equal(0, Read(ctx, "incoming_damage_3s"));
        Assert.Equal(SimTime.FromSeconds(4), tank.NextChange(ctx));

        Assert.Equal(0, Read(ctx, "member.incoming_damage_3s"));
        ctx.AplMember = Member(ctx, "Frosty");
        Assert.Equal(200, Read(ctx, "member.incoming_damage_3s"), 6);
        Assert.Equal(200, Read(ctx, "member.incoming_hits_3s"), 6);
        ctx.AplMember = null;
        Assert.Equal("Tanky", CastAt(Fight, c => { c.RunUntil(SimTime.FromSeconds(1)); Hit(c, Member(c, "Tanky"), 1000); Hit(c, Member(c, "Frosty"), 200); },
            "actions=test_heal,target_if=max:member.incoming_damage_3s")!.Spec.Name);

        ctx.RunUntil(SimTime.FromSeconds(4));
        Assert.Equal(0, Read(ctx, "tank.incoming_damage_3s"));
        Assert.Equal(1100, Read(ctx, "tank.incoming_damage_5s"), 6);
        ctx.Kill(tanky);
        Assert.Equal(0, Read(ctx, "tank.incoming_damage_5s"));
        Assert.Equal(SimTime.Infinite, tank.NextChange(ctx));
        Assert.Empty(heal.Targets);
    }

    [Fact]
    public void Target_Ally_Heals_The_Member_Target_If_Picks()
    {
        PartyMember? Healed(string list)
        {
            var (ctx, _, _) = Fight();
            var weapon = new Core.Customization.Weapons.TwilightSkybolt();
            weapon.Equip(ctx.Player);
            Wounded(ctx);
            var before = ctx.Party.ToDictionary(m => m, m => m.Health.Current);
            var enemy = ctx.Player.CurrentTarget!;
            var enemyHealth = enemy.CurrentHealth;
            Assert.True(AplParser.ParseScript(list).Bind(ctx.Player).TryAct(ctx));
            var healed = ctx.Party.Where(m => m.Health.Current > before[m]).ToList();
            if (healed.Count == 0) Assert.True(enemy.CurrentHealth < enemyHealth);
            return healed.SingleOrDefault();
        }

        Assert.Equal("Leafy", Healed("actions=twilight_skybolt,target_ally=1,target_if=min:member.health.pct")!.Spec.Name);
        Assert.Equal("Tanky", Healed("actions=twilight_skybolt,target_ally=1,target_if=member.role.tank&!member.is_hero,if=member.health.pct<60")!.Spec.Name);
        Assert.Equal("Leafy", Healed("actions=twilight_skybolt,target_ally=1,target_if=min:member.health.pct,use_off_gcd=1,if=party.health.pct.min<70")!.Spec.Name);
        Assert.Null(Healed("actions=twilight_skybolt"));

        var vocabulary = AplVocabulary.For("Xavian");
        Assert.Contains("twilight_skybolt", vocabulary.AllyTargets);
        Assert.DoesNotContain("brilliant_flare", vocabulary.AllyTargets);
        var check = vocabulary.CheckList("actions=twilight_skybolt,target_ally=1,target_if=min:member.health.pct\nactions+=/sun_strike,target_ally=1");
        Assert.Equal(["Line 2: `sun_strike` heals no ally; `target_ally` has no effect."], check.Tokens.Where(t => t.Problem != null).Select(t => t.Problem));
    }

    [Fact]
    public void The_Decision_Runs_As_A_Hit_Leaves_The_Window()
    {
        var (ctx, heal, _) = Fight();
        var program = AplParser.ParseScript("actions=test_heal,if=incoming_damage_3s=0").Bind(ctx.Player);
        ctx.RunUntil(SimTime.FromSeconds(1));
        Hit(ctx, ctx.HeroMember, 1000);

        Assert.False(program.TryAct(ctx));
        Assert.Equal(SimTime.FromSeconds(4), program.NextChange(ctx));
        ctx.RunUntil(SimTime.FromMilliseconds(3999));
        Assert.False(program.TryAct(ctx));
        ctx.RunUntil(SimTime.FromSeconds(4));
        Assert.True(program.TryAct(ctx));
        Assert.Equal([ctx.HeroMember], heal.Targets);
    }

    [Fact]
    public void The_Absorbs_End_Is_A_Change()
    {
        var (ctx, _, _) = Fight();
        ctx.ApplyAbsorb(ctx.HeroMember, ctx.Player, 996, 1000, 12, 0.5);
        var bound = BoundExpression.Bind(AplParser.ParseExpression("absorb>0"), ctx.Player);

        Assert.Equal(SimTime.FromSeconds(12), bound.NextChange(ctx));
        ctx.RunUntil(SimTime.FromSeconds(12));
        Assert.False(bound.Evaluate(ctx));
    }

    private static PartyMember? CastAt(Func<PartyFight> fight, Action<SimulationContext> health, string list)
    {
        PartyMember? Run(bool bound)
        {
            var (ctx, heal, raise) = fight();
            health(ctx);
            var lists = AplParser.ParseScript(list);
            var action = lists.Actions[0];
            var cast = bound ? lists.Bind(ctx.Player).TryAct(ctx) : action.CanExecute(ctx.Player, ctx) && action.Execute(ctx.Player, ctx);
            var targets = heal.Targets.Concat(raise.Targets).ToList();
            Assert.Equal(cast ? 1 : 0, targets.Count);
            return targets.SingleOrDefault();
        }
        var boundPick = Run(bound: true);
        Assert.Equal(boundPick?.Spec.Name, Run(bound: false)?.Spec.Name);
        return boundPick;
    }

    private static void Wounded(SimulationContext ctx)
    {
        Member(ctx, "Tanky").Health.Lose(0.5 * Member(ctx, "Tanky").Health.Max, ctx);
        Member(ctx, "Leafy").Health.Lose(0.7 * Member(ctx, "Leafy").Health.Max, ctx);
        Member(ctx, "Frosty").Health.Lose(0.2 * Member(ctx, "Frosty").Health.Max, ctx);
    }

    [Fact]
    public void Target_If_Min_Picks_The_Member_With_The_Least_Health()
    {
        Assert.Equal("Leafy", CastAt(Fight, Wounded, "actions=test_heal,target_if=min:member.health.pct")!.Spec.Name);
        Assert.Equal("Tanky", CastAt(Fight, Wounded, "actions=test_heal,target_if=max:member.health.deficit")!.Spec.Name);
        Assert.True(CastAt(Fight, Wounded, "actions=test_heal")!.IsHero);
        Assert.Equal("Leafy", CastAt(Fight, Wounded, "actions=test_heal,target_if=min:member.health.pct,if=member.role.healer&member.health.pct<31")!.Spec.Name);
        Assert.Null(CastAt(Fight, Wounded, "actions=test_heal,target_if=min:member.health.pct,if=member.role.tank"));
    }

    [Fact]
    public void Target_If_First_Picks_The_First_Member_In_Party_Order_Where_It_Holds()
    {
        Assert.Equal("Tanky", CastAt(Fight, Wounded, "actions=test_heal,target_if=first:member.health.pct<60")!.Spec.Name);
        Assert.Equal("Frosty", CastAt(Fight, Wounded, "actions=test_heal,target_if=member.role.dps")!.Spec.Name);
        Assert.True(CastAt(Fight, Wounded, "actions=test_heal,target_if=first:member.health.pct>90")!.IsHero);
        Assert.Null(CastAt(Fight, Wounded, "actions=test_heal,target_if=first:member.health.pct<10"));
    }

    [Fact]
    public void A_Dead_Member_Action_Is_Ready_With_A_Dead_Member_Alone()
    {
        Assert.Null(CastAt(Fight, Wounded, "actions=test_raise"));
        Assert.Null(CastAt(Fight, Wounded, "actions=test_raise,target_if=min:member.health.pct"));

        void TwoDead(SimulationContext ctx)
        {
            ctx.Kill(Member(ctx, "Leafy"));
            ctx.Kill(Member(ctx, "Frosty"));
        }
        Assert.Equal("Leafy", CastAt(Fight, TwoDead, "actions=test_raise")!.Spec.Name);
        Assert.Equal("Frosty", CastAt(Fight, TwoDead, "actions=test_raise,target_if=member.role.dps")!.Spec.Name);
        Assert.Null(CastAt(Fight, TwoDead, "actions=test_raise,target_if=member.role.tank"));
    }

    [Theory]
    [MemberData(nameof(AplParserTests.EveryNewPath), MemberType = typeof(AplParserTests))]
    public void Each_Path_Reads_The_Same_Bound_And_Interpreted_On_A_Party(string path)
    {
        var (ctx, _, _) = Fight();
        Wounded(ctx);
        Hit(ctx, ctx.HeroMember, 1000);
        ctx.ApplyAbsorb(Member(ctx, "Tanky"), ctx.Player, 996, 400, 12, 0.5);
        Member(ctx, "Tanky").Actor.Auras.Apply(AuraDef.Internal("Solar Shield", 8), SimTime.Zero);
        foreach (var name in new[] { null, "Tanky", "Leafy" })
        {
            ctx.AplMember = name == null ? null : Member(ctx, name);
            Read(ctx, path);
        }
    }

    [Fact]
    public void An_Action_With_No_Living_Member_Is_Skipped()
    {
        void AllDead(SimulationContext ctx)
        {
            foreach (var member in ctx.Party) ctx.Kill(member);
        }
        Assert.Null(CastAt(Fight, AllDead, "actions=test_heal,target_if=min:member.health.pct"));
        Assert.Null(CastAt(Fight, AllDead, "actions=test_heal"));

        var (ctx, _, _) = Fight();
        AllDead(ctx);
        var action = Assert.IsType<BoundAplAction>(AplParser.ParseScript("actions=test_heal,target_if=min:member.health.pct").Bind(ctx.Player).Actions[0]);
        Assert.False(action.CanExecute(ctx));
        Assert.False(action.Execute(ctx).Succeeded);
    }

    [Fact]
    public void A_Decision_With_The_New_Values_Allocates_Nothing()
    {
        var (ctx, _, _) = Fight();
        Wounded(ctx);
        Hit(ctx, ctx.HeroMember, 1000);
        var program = AplParser.ParseScript("""
            actions=test_heal,target_if=min:member.health.pct,if=member.health.pct<20&member.buff.test_ward.up
            actions+=/test_raise,target_if=first:member.role.dps
            actions+=/test_heal,if=party.health.pct.min<10|party.below.20>=2|incoming_damage_5s.pct>50|absorb>0|tank.health.pct<5
            actions+=/sun_strike,if=health.pct<0|incoming_damage_5s.pct>500|party.below.1>9|party.deficit<0|healer.health.pct<0|member.health.pct<0
            """).Bind(ctx.Player);
        for (var i = 0; i < 3; i++)
        {
            Assert.False(program.TryAct(ctx));
            program.NextChange(ctx);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            program.TryAct(ctx);
            program.NextChange(ctx);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Theory]
    [InlineData("health.pct<50&incoming_damage_3s.pct>20")]
    [InlineData("party.below.40>=2|party.deficit>party.health.pct.avg")]
    [InlineData("member.buff.solar_shield.remains<2&member.role.tank&!member.is_hero")]
    [InlineData("tank.health.pct<healer.health.pct+absorb%member.absorb")]
    public void New_Values_Parse_Format_And_Check(string text)
    {
        var expression = AplParser.ParseExpression(text);
        var formatted = AplFormatter.Format(expression);
        Assert.Equal(formatted, AplFormatter.Format(AplParser.ParseExpression(formatted)));

        var check = AplVocabulary.For("Xavian").Check(text);
        Assert.Null(check.Error);
        Assert.All(check.Tokens, t => Assert.NotEqual(AplTokenKind.Unknown, t.Kind));
    }

    [Theory]
    [InlineData("member.health", "`member` has no value `health`")]
    [InlineData("member.buff.solar_shield.stack", "`member.buff` has no property `stack`")]
    [InlineData("member.buff.no_such_aura.up", "Xavian has no aura named `no_such_aura`")]
    [InlineData("incoming_damage_0s", "no value or resource named `incoming_damage_0s`")]
    [InlineData("party.below.x", "no value or resource named `party.below.x`")]
    public void A_Wrong_Member_Or_Numbered_Path_Is_Unknown(string text, string problem)
    {
        var token = Assert.Single(AplVocabulary.For("Xavian").Check(text).Tokens);
        Assert.Equal(AplTokenKind.Unknown, token.Kind);
        Assert.Contains(problem, token.Problem);
    }
}
