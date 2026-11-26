using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>The healers' weapon ability Twilight Skybolt: its damage and heal, Eclipse's cycle and its charges.</summary>
public class TwilightSkyboltTests
{
    /// <summary>
    /// A hero of 300 main attribute (Xavian: the base 100 and 200 of gear) and Expertise 0 with Twilight Skybolt, in a fight
    /// with a Helena member and one enemy, the heals scripted to no crit and spread 1.
    /// </summary>
    private static (SimulationContext Ctx, TwilightSkybolt Skybolt, PartyMember Tank, EnemyTarget Enemy, ScriptedHeals Heals) Fight()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500, WeaponAbilityId = TwilightSkybolt.AbilityId });
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty([new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700)]);
        var heals = new ScriptedHeals(ctx.Outcomes);
        ctx.Outcomes = heals;
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        return (ctx, Assert.IsType<TwilightSkybolt>(hero.WeaponAbility), ctx.Party[1], enemy, heals);
    }

    [Fact]
    public void The_Weapon_Ability_Has_The_Game_Datas_Values()
    {
        var (_, skybolt, _, _, _) = Fight();
        // Game data: ability 156 of weapon power 350.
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
        var healed = new List<(PartyMember Member, double Amount)>();
        ctx.Player.OnHealingDone += (done, _, member, _) => healed.Add((member, done.Raw));

        for (int i = 0; i < 4; i++) skybolt.Execute(ctx, null!);

        // 19.104 x 300 = 5731.2, then x 1.3 and x 1.6 with 1 and 2 Eclipse stacks, then the cycle starts again.
        Assert.All(healed, h => Assert.Same(tank, h.Member));
        Assert.Equal([5731.2, 7450.56, 9169.92, 5731.2], healed.Select(h => Math.Round(h.Amount, 6)));
        Assert.Equal(1, ctx.Player.Auras.GetStacks(TwilightSkybolt.Eclipse, ctx.CurrentTime));
    }

    [Fact]
    public void On_An_Enemy_A_Cast_Deals_Its_Damage_Times_Eclipse()
    {
        var (ctx, skybolt, _, enemy, _) = Fight();
        var hits = new List<(double Amount, bool Crit)>();
        ctx.Player.OnDamageDealt += (in hit) => { if (hit.AbilityId == TwilightSkybolt.AbilityId) hits.Add((hit.Amount, hit.IsCrit)); };

        for (int i = 0; i < 3; i++) skybolt.Execute(ctx, enemy);

        // 9.552 x 300 = 2865.6 at Eclipse 0, 1 and 2 stacks, each within the spread of ±10% (x 2 on a crit).
        double[] power = [1.0, 1.3, 1.6];
        Assert.Equal(3, hits.Count);
        for (int i = 0; i < 3; i++)
        {
            double ratio = hits[i].Amount / (2865.6 * power[i] * (hits[i].Crit ? 2.0 : 1.0));
            Assert.InRange(ratio, 0.9, 1.1);
        }
        Assert.Equal(0, ctx.Player.Auras.GetStacks(TwilightSkybolt.Eclipse, ctx.CurrentTime));
    }
}
