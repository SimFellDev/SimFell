using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

/// <summary>
/// The terms of a healer's sim that the party's deaths measure found (healer-sim-deaths): a DPS member's own mitigation and
/// healing, Storm Shield on every member, a Helena member's auras on the others, and the Cithrel's Fall enemy values. The
/// values are numbers.
/// </summary>
public class HealerSimDeathTermsTests
{
    private static readonly DamageTakenShares Shares = new(0.1, 0.2, 0.3);

    // A healer hero (Vigour) with a tank member of tankHero and an Elarion member of Armor 539.
    private static (SimulationContext Ctx, EnemyTarget Enemy) HealerFight(string tankHero = "Xavian")
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Vigour" }));
        ctx.MakeParty([new("Tanky", Role.Tank, tankHero, 500, 900, Shares), new("Archer", Role.Dps, "Elarion", 450, 539, OwnDamageTaken: DpsMemberDamageTaken.For("Elarion"))]);
        return (ctx, ctx.AddEnemy(1, 1, "Imp", maxHealth: 1_000_000));
    }

    private static IncomingHit Magic(EnemyTarget enemy) => new(enemy, 5, "Strike", 1000, DamageSchool.Magic, EffectCalculationPresets.EnemyMagicalDirect.Flags);

    private static IncomingHit Physical(EnemyTarget enemy) => new(enemy, 5, "Strike", 1000, DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalArea.Flags);

    [Fact]
    public void A_Dps_Members_Own_Mitigation_And_Healing_Are_Their_Numbers()
    {
        Assert.Equal(0.6679 * (1 - 0.1461), DpsMemberDamageTaken.For("Ardeos"), 12);
        Assert.Equal(0.7101 * (1 - 0.1058), DpsMemberDamageTaken.For("elarion"), 12);
        Assert.Equal(0.6684 * (1 - 0.1375), DpsMemberDamageTaken.For("Gunde"), 12);
        Assert.Equal(0.7176 * (1 - 0.1225), DpsMemberDamageTaken.For("Mara"), 12);
        Assert.Equal(0.7079 * (1 - 0.1643), DpsMemberDamageTaken.For("Rime"), 12);
        Assert.Equal(0.6977 * (1 - 0.0909), DpsMemberDamageTaken.For("Tariq"), 12);
        Assert.Equal(1, DpsMemberDamageTaken.For("Helena"));
        // A party line's DPS member has its hero's share; a tank or healer member none.
        Assert.Equal(DpsMemberDamageTaken.For("Elarion"), PartyMemberLine.Parse("A,hero=Elarion").Resolve(500, 500).OwnDamageTaken);
        Assert.Equal(1.0, PartyMemberLine.Parse("T,hero=Helena").Resolve(500, 500).OwnDamageTaken);
        Assert.Equal(1.0, PartyMemberLine.Parse("H,role=healer").Resolve(500, 500).OwnDamageTaken);
        // Every DPS record of the game data has its share.
        Assert.All(GameHeroData.Heroes.Where(h => h.Role == Role.Dps), h => Assert.NotEqual(1, DpsMemberDamageTaken.For(h.Name)));
    }

    [Fact]
    public void A_Dps_Member_Takes_Its_Share_Of_The_Formulas_Damage()
    {
        var (ctx, enemy) = HealerFight();
        var archer = ctx.Party[2];

        var magic = ctx.DealDamageTo(archer, Magic(enemy));
        var physical = ctx.DealDamageTo(archer, Physical(enemy));
        var hero = ctx.DealDamageTo(ctx.HeroMember, Magic(enemy));
        var tank = ctx.DealDamageTo(ctx.Party[1], Magic(enemy));

        // 0.7101 × 0.8942 = 0.63497 of 1000, and of 1000 × ArmorMultiplier(539) 707.66.
        Assert.Equal(634.97, Math.Round(magic.Amount, 2));
        Assert.Equal(449.34, Math.Round(physical.Amount, 2));
        Assert.Equal(1000, magic.Unmitigated, 9);
        // The hero and a tank member take none of it.
        Assert.Equal(1.0, ctx.HeroMember.OwnDamageTaken);
        Assert.Equal(1000, hero.Amount, 9);
        Assert.Equal(300, tank.Amount, 9);
    }

    [Fact]
    public void A_Dps_Member_In_Another_Heros_Sim_Takes_No_Share()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Rime" }));
        ctx.MakeParty([new("Archer", Role.Dps, "Elarion", 450, 539, OwnDamageTaken: DpsMemberDamageTaken.For("Elarion"))]);

        Assert.False(ctx.Party[1].TakesDamage);
        Assert.Equal(1.0, ctx.Party[1].OwnDamageTaken);
    }

    [Fact]
    public void Storm_Shield_Shields_Each_Member_With_No_Tank_Shares()
    {
        var (ctx, enemy) = HealerFight();
        var archer = ctx.Party[2];

        Assert.False(StormShield.ShieldsMember(ctx.HeroMember));
        Assert.False(StormShield.ShieldsMember(ctx.Party[1]));
        Assert.True(StormShield.ShieldsMember(archer));
        archer.Actor.Auras.Apply(StormShield.Shield, ctx.CurrentTime);
        var shielded = ctx.DealDamageTo(archer, Magic(enemy));

        // × 0.5 (row StormShield.ShieldBuff.IncomingDamageMultiplier) × Elarion's 0.63497.
        Assert.Equal(0.5, StormShield.Constants.ShieldBuffIncomingDamageMultiplier);
        Assert.Equal(317.49, Math.Round(shielded.Amount, 2));
    }

    [Fact]
    public void A_Helena_Members_Auras_Scale_The_Other_Members_Hits_While_It_Lives()
    {
        var effect = TankMemberEffects.For("Helena", 0)!;
        // 1 − 0.175 × 0.3751 and 1 − 0.2 × 0.0563.
        Assert.Equal(0.93436, effect.AllyDamageTaken, 5);
        Assert.Equal(0.98874, effect.AllyMagicDamageTaken, 5);
        Assert.Equal((1.0, 1.0), (TankMemberEffects.For("Meiko", 0)!.AllyDamageTaken, TankMemberEffects.For("Xavian", 0)!.AllyMagicDamageTaken));

        var (ctx, enemy) = HealerFight("Helena");
        var physical = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 5, "Strike", 1000, DamageSchool.Physical, EffectCalculationFlags.None));
        var magic = ctx.DealDamageTo(ctx.HeroMember, Magic(enemy));
        var tank = ctx.DealDamageTo(ctx.Party[1], Magic(enemy));
        var dps = ctx.DealDamageTo(ctx.Party[2], Magic(enemy));
        ctx.Kill(ctx.Party[1]);
        var alone = ctx.DealDamageTo(ctx.HeroMember, Magic(enemy));

        Assert.Equal(934.36, Math.Round(physical.Amount, 2));
        Assert.Equal(923.84, Math.Round(magic.Amount, 2));
        // The tank member's shares have its own auras; the DPS member has its own share too.
        Assert.Equal(300, tank.Amount, 9);
        Assert.Equal(586.61, Math.Round(dps.Amount, 2));
        Assert.Equal(1000, alone.Amount, 9);
    }

    [Fact]
    public void A_Replay_Has_No_Helena_Member_Term()
    {
        var (ctx, enemy) = HealerFight("Helena");
        ctx.Player.FollowsLog = true;

        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Magic(enemy)).Amount, 9);
    }

    [Fact]
    public void A_Training_Dummys_Pattern_Hit_Takes_No_Member_Term()
    {
        var (ctx, _) = HealerFight("Helena");
        var dummy = ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 1_000_000);
        dummy.IsTrainingDummy = true;

        Assert.Equal(1000, ctx.DealDamageTo(ctx.Party[2], Magic(dummy)).Amount, 9);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Magic(dummy)).Amount, 9);
    }

    [Fact]
    public void Path_To_Oblivions_Burst_Divides_Among_Its_Members()
    {
        var script = new Core.Dungeons.CithrelsFall.CithrelScript();
        var slot = GameCreatures.ById(CithrelGameCreature.ID)!.Abilities.First(s => s.AbilityId == 764);
        var burst = slot.Hits.Single(h => h.EffectId == 937);
        var pool = slot.Hits.Single(h => h.EffectId == 938);

        Assert.Equal(4, script.HitDivisor(slot, burst, 4));
        Assert.Equal(1, script.HitDivisor(slot, burst, 0));
        Assert.Equal(1, script.HitDivisor(slot, pool, 4));
        var tuning = EnemyAbilityTuning.Logged;
        Assert.Equal((0.985, 1.0, 0.015), (tuning.HitShare(764), tuning.PickedHitShare(764)!.Value, tuning.EffectShare(764, 938)));
    }

    [Fact]
    public void The_Cithrels_Fall_Values_Are_Their_Numbers()
    {
        var tuning = EnemyAbilityTuning.Logged;

        Assert.Equal((0.222, 0.556), (tuning.HitShare(2086), tuning.PickedHitShare(2086)!.Value));
        Assert.Equal((0.500, 1.00), (tuning.StopShare(2086), tuning.StopSeconds(2086)));
        Assert.Equal((0.051, 0.077), (tuning.HitShare(2085), tuning.PickedHitShare(2085)!.Value));
        Assert.Equal((0.271, 1.53), (tuning.StopShare(218), tuning.StopSeconds(218)));
        Assert.Equal((0.543, 1.33), (tuning.CrowdControlStopShare(218), tuning.CrowdControlStopSeconds(218)));
        Assert.Equal((0.443, 1.78), (tuning.CrowdControlStopShare(2088), tuning.CrowdControlStopSeconds(2088)));
        Assert.Equal(0, tuning.EffectShare(743, 900));
        Assert.Equal(1, tuning.EffectShare(743, 899));
        Assert.Equal(0.143, tuning.EffectShare(2088, 2879));
    }
}
