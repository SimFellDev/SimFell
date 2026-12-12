using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class TwilightSkyboltTests
{
    private readonly record struct SkyboltFight(SimulationContext Ctx, TwilightSkybolt Skybolt, PartyMember Tank, EnemyTarget Enemy, ScriptedHeals Heals);

    private readonly record struct HealedMember(PartyMember Member, double Amount);

    private readonly record struct SkyboltHit(double Amount, bool Crit);

    private static SkyboltFight Fight()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500, WeaponAbilityId = TwilightSkybolt.AbilityId });
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty([new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700)]);
        var heals = new ScriptedHeals(ctx.Outcomes);
        ctx.Outcomes = heals;
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        return new SkyboltFight(ctx, Assert.IsType<TwilightSkybolt>(hero.WeaponAbility), ctx.Party[1], enemy, heals);
    }

    [Fact]
    public void The_Weapon_Ability_Has_The_Game_Datas_Values()
    {
        var (_, skybolt, _, _, _) = Fight();
        Assert.Equal(156, TwilightSkybolt.AbilityId);
        Assert.Equal(9.552, TwilightSkybolt.Constants.DamagePrimaryAttributeCoefficient);
        Assert.Equal(19.104, TwilightSkybolt.Constants.HealPrimaryAttributeCoefficient);
        Assert.Equal(0.3, TwilightSkybolt.Constants.PowerChargeBonusPerStack);
        Assert.Equal(2, skybolt.MaxCharges);
        Assert.Equal(20.0, skybolt.Cooldown.TotalSeconds);
        Assert.True(skybolt.ChargesRechargeWithHaste);
        Assert.True(skybolt.IgnoresCooldownRecovery);
        Assert.True(skybolt.IgnoresGcd);
        Assert.True(skybolt.IsInstant);
    }

    [Fact]
    public void With_No_Enemy_A_Cast_Heals_The_Member_With_The_Least_Health_And_Eclipse_Raises_The_Next_Two()
    {
        var (ctx, skybolt, tank, _, _) = Fight();
        tank.Health.Lose(tank.Health.Max - 1, ctx);
        var healed = new List<HealedMember>();
        ctx.Player.OnHealingDone += (done, _, member, _) => healed.Add(new HealedMember(member, done.Raw));

        for (var i = 0; i < 4; i++) skybolt.Execute(ctx, null!);

        Assert.All(healed, h => Assert.Same(tank, h.Member));
        Assert.Equal([5731.2, 7450.56, 9169.92, 5731.2], healed.Select(h => Math.Round(h.Amount, 6)));
        Assert.Equal(1, ctx.Player.Auras.GetStacks(TwilightSkybolt.Eclipse, ctx.CurrentTime));
    }

    [Fact]
    public void On_An_Enemy_A_Cast_Deals_Its_Damage_Times_Eclipse()
    {
        var (ctx, skybolt, _, enemy, _) = Fight();
        var hits = new List<SkyboltHit>();
        ctx.Player.OnDamageDealt += (in hit) => { if (hit.AbilityId == TwilightSkybolt.AbilityId) hits.Add(new SkyboltHit(hit.Amount, hit.IsCrit)); };

        for (var i = 0; i < 3; i++) skybolt.Execute(ctx, enemy);

        double[] power = [1.0, 1.3, 1.6];
        Assert.Equal(3, hits.Count);
        for (var i = 0; i < 3; i++)
        {
            var ratio = hits[i].Amount / (2865.6 * power[i] * (hits[i].Crit ? 2.0 : 1.0));
            Assert.InRange(ratio, 0.9, 1.1);
        }
        Assert.Equal(0, ctx.Player.Auras.GetStacks(TwilightSkybolt.Eclipse, ctx.CurrentTime));
    }
}
