using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class PerkEnchantTests
{
    [Theory]
    [InlineData("Aeona", "Unfolding Doom", 45, 40)]
    [InlineData("Aeona", "Revert Magic", 6, 5)]
    [InlineData("Helena", "Shields Up", 30, 27)]
    [InlineData("Meiko", "Stone Shield", 30, 27)]
    [InlineData("Sylvie", "Ironleaf Ward", 60, 54)]
    [InlineData("Sylvie", "Cure Ailment", 6, 5)]
    [InlineData("Vigour", "Lightshaper's Ward", 60, 54)]
    [InlineData("Vigour", "Remove Magic", 6, 5)]
    [InlineData("Xavian", "Shining Halo", 30, 27)]
    public void The_Tower_Shortens_The_Cooldown_Of_The_Heros_Ability(string hero, string ability, double without, double with)
    {
        Assert.Equal(without, Cooldown(hero), 3);
        Assert.Equal(with, Cooldown(hero, TheTower.ProtectiveEnchantId), 3);

        double Cooldown(string name, params int[] enchantIds) =>
            Fight(name, enchantIds).Context.Player.Abilities.Single(a => a.Name == ability).Cooldown.TotalSeconds;
    }

    [Theory]
    [InlineData(false, 0.0, 40.0)]
    [InlineData(false, 0.1, 36.0)]
    [InlineData(true, 0.0, 25.0)]
    [InlineData(true, 0.1, 22.5)]
    public void The_Tower_Takes_5_Seconds_Off_Unfolding_Doom_After_Chrono_Trigger_And_Before_Cooldown_Reduction(
        bool chronoTrigger, double cooldownReduction, double seconds)
    {
        var build = new CharacterBuild { Hero = "Aeona", Stamina = 500, PrimaryStat = 200, LegendaryItemIds = chronoTrigger ? [ChronoTrigger.ChestItemId] : [] };
        build.Augmentations.Add(new BuildEntry(TheTower.ProtectiveEnchantId));
        var aeona = (Aeona)HeroImporter.Import(build);
        aeona.ResetForIteration();
        aeona.Stats.CooldownReductionPct = cooldownReduction;
        var ctx = new SimulationContext(aeona);
        aeona.UnfoldingDoom.TriggerCooldown(ctx);
        var rate = aeona.CooldownRate(aeona.UnfoldingDoom, ctx.CurrentTime);
        Assert.Equal(seconds, rate * aeona.GetCooldownRemains(aeona.UnfoldingDoom, ctx.CurrentTime), 2);
    }

    [Fact]
    public void The_Tower_And_Cooldown_Reduction_Shorten_The_Recharge_Of_A_Shields_Up_Charge()
    {
        var (ctx, _) = Fight("Helena", TheTower.ProtectiveEnchantId);
        var helena = ctx.Player;
        var shieldsUp = helena.GetAbility<ShieldsUp>()!;
        helena.Stats.CooldownReductionPct = 0.1;
        Assert.Equal(2, shieldsUp.MaxCharges);
        shieldsUp.TriggerCooldown(ctx);
        var rate = helena.CooldownRate(shieldsUp, ctx.CurrentTime);
        Assert.Equal(24.3, rate * (helena.CooldownOf(shieldsUp).NextChargeAt - ctx.CurrentTime).TotalSeconds, 2);
    }

    private readonly record struct FightRun(SimulationContext Context, EnemyTarget Enemy);

    private static FightRun Fight(string hero, params int[] enchantIds)
    {
        var build = new CharacterBuild { Hero = hero, Stamina = 500, PrimaryStat = 200 };
        build.Augmentations.AddRange(enchantIds.Select(id => new BuildEntry(id)));
        var player = HeroImporter.Import(build);
        player.ResetForIteration();
        var ctx = new SimulationContext(player) { Deaths = true };
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        player.BeginFight(ctx);
        return new FightRun(ctx, ctx.AddEnemy(1, 1, "Enemy"));
    }

    private static void Cast(SimulationContext ctx, Ability ability, EnemyTarget enemy)
    {
        ctx.BeginCast(ctx.Player, ability, enemy, force: true);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(0.01));
    }

    [Fact]
    public void The_Dragon_Gives_An_Absorb_Of_6_Percent_Of_Max_Health_At_Shields_Up()
    {
        var (ctx, enemy) = Fight("Helena", TheDragon.ProtectiveEnchantId);
        var max = ctx.HeroMember.Health.Max;
        Assert.Equal(0.06, ctx.Player.PerkRow!.DragonMaxHealthShare);
        Assert.Equal(984, ctx.Player.PerkRow.TriggerAbilityId);

        Cast(ctx, ctx.Player.GetAbility<ShieldSlam>()!, enemy);
        Assert.Empty(ctx.HeroMember.Absorbs);
        Cast(ctx, ctx.Player.GetAbility<ShieldsUp>()!, enemy);
        var absorb = Assert.Single(ctx.HeroMember.Absorbs);
        Assert.Equal(2854, absorb.EffectId);
        Assert.Equal(0.06 * max, absorb.Amount, 6);
        Assert.Equal(0.5, absorb.ConsumptionScaler);
        Assert.Equal(2074, absorb.Ability?.Id);
        Assert.Equal(12.0, (absorb.EndTime - ctx.CurrentTime).TotalSeconds, 1);
        Cast(ctx, ctx.Player.GetAbility<ShieldsUp>()!, enemy);
        Assert.Single(ctx.HeroMember.Absorbs);
    }

    [Fact]
    public void The_Viper_Heals_30_Percent_Of_Damage_Dealt_For_8_Seconds_After_Shields_Up()
    {
        var (ctx, enemy) = Fight("Helena", TheViper.ProtectiveEnchantId);
        var max = ctx.HeroMember.Health.Max;
        ctx.HeroMember.Health.Lose(0.5 * max, ctx);
        var heals = new List<HealingDone>();
        ctx.Player.OnHealingDone += (done, ability, _, _) => { if (ability?.Id == 1002860) heals.Add(done); };

        ctx.ApplyDamage(ctx.Player, enemy, 1000, canCrit: false);
        Assert.Empty(heals);
        Cast(ctx, ctx.Player.GetAbility<ShieldsUp>()!, enemy);
        Assert.True(ctx.Player.Auras.HasAura(TheViper.Buff, ctx.CurrentTime));
        Assert.Equal(8.0, TheViper.Buff.Duration.TotalSeconds);
        heals.Clear();
        var dealt = ctx.ApplyDamage(ctx.Player, enemy, 1000, canCrit: false);
        var heal = Assert.Single(heals);
        Assert.True(dealt > 0);
        Assert.Equal(0.3 * dealt, heal.Amount + heal.Overheal, 6);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(8.1));
        heals.Clear();
        ctx.ApplyDamage(ctx.Player, enemy, 1000, canCrit: false);
        Assert.Empty(heals);
    }

    [Fact]
    public void A_Hero_With_No_Row_Read_Has_No_Trigger()
    {
        var (ctx, enemy) = Fight("Rime", TheDragon.ProtectiveEnchantId, TheViper.ProtectiveEnchantId);
        Assert.Null(ctx.Player.PerkRow);
        Cast(ctx, ctx.Player.Abilities.First(a => a.Category == AbilityCategory.Defensive), enemy);
        Assert.Empty(ctx.HeroMember.Absorbs);
        Assert.False(ctx.Player.Auras.HasAura(TheViper.Buff, ctx.CurrentTime));
    }
}
