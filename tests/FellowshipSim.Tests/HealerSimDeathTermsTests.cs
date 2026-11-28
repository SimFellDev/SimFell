using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

/// <summary>
/// The terms of a healer's sim that the party's deaths measure found (healer-sim-deaths): a DPS member's own mitigation and
/// healing, Storm Shield's damage taken on a member, and a Helena member's auras on the others. The values are numbers.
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
    public void A_Dps_Members_Mitigation_And_Sustain_Are_Their_Numbers()
    {
        Assert.Equal(0.7220, DpsMemberDamageTaken.For("Ardeos"), 12);
        Assert.Equal(0.6069, DpsMemberDamageTaken.For("elarion"), 12);
        Assert.Equal(0.7143, DpsMemberDamageTaken.For("Gunde"), 12);
        Assert.Equal(0.6225, DpsMemberDamageTaken.For("Mara"), 12);
        Assert.Equal(0.6034, DpsMemberDamageTaken.For("Rime"), 12);
        Assert.Equal(0.5433, DpsMemberDamageTaken.For("Tariq"), 12);
        Assert.Equal(1, DpsMemberDamageTaken.For("Helena"));
        Assert.Equal([0.8424, 0.8835, 0.8769, 0.8608, 0.8470, 0.8923],
            new[] { "Ardeos", "Elarion", "Gunde", "Mara", "Rime", "Tariq" }.Select(DpsMemberDamageTaken.SustainFor));
        Assert.Equal([0.6245, 0.7611, 0.4279], new[] { "Helena", "Meiko", "Xavian" }.Select(TankMemberShares.SustainFor));
        // A party line's DPS member has its hero's mitigation and sustain; a tank member its hero's sustain; a healer member none.
        Assert.Equal(DpsMemberDamageTaken.For("Elarion"), PartyMemberLine.Parse("A,hero=Elarion").Resolve(500, 500).OwnDamageTaken);
        Assert.Equal(0.8835, PartyMemberLine.Parse("A,hero=Elarion").Resolve(500, 500).Sustain);
        Assert.Equal(0.6245, PartyMemberLine.Parse("T,hero=Helena").Resolve(500, 500).Sustain);
        Assert.Equal(0.5, PartyMemberLine.Parse("T,hero=Helena,sustain=0.5").Resolve(500, 500).Sustain);
        Assert.Equal(1.0, PartyMemberLine.Parse("H,role=healer").Resolve(500, 500).Sustain);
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

        // Elarion's mitigation 0.6069 of 1000, and of 1000 × ArmorMultiplier(539) 707.66.
        Assert.Equal(606.90, Math.Round(magic.Amount, 2));
        Assert.Equal(429.47, Math.Round(physical.Amount, 2));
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
    public void Storm_Shield_Halves_A_Members_Damage_Taken()
    {
        var (ctx, enemy) = HealerFight();
        var archer = ctx.Party[2];

        archer.Actor.Auras.Apply(StormShield.Shield, ctx.CurrentTime);
        var shielded = ctx.DealDamageTo(archer, Magic(enemy));

        // × 0.5 (row StormShield.ShieldBuff.IncomingDamageMultiplier) × Elarion's 0.6069.
        Assert.Equal(0.5, StormShield.Constants.ShieldBuffIncomingDamageMultiplier);
        Assert.Equal(303.45, Math.Round(shielded.Amount, 2));
    }

    [Fact]
    public void A_Helena_Members_Auras_Scale_The_Other_Members_Hits_While_It_Lives()
    {
        var effect = TankMemberEffects.For("Helena")!;
        // 1 − 0.175 × 0.3751 and 1 − 0.2 × 0.0563.
        Assert.Equal(0.93436, effect.AllyDamageTaken, 5);
        Assert.Equal(0.98874, effect.AllyMagicDamageTaken, 5);
        Assert.Equal((1.0, 1.0), (TankMemberEffects.For("Meiko")!.AllyDamageTaken, TankMemberEffects.For("Xavian")!.AllyMagicDamageTaken));

        var (ctx, enemy) = HealerFight("Helena");
        var physical = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 5, "Strike", 1000, DamageSchool.Physical, TestFlags.NoRoll));
        var magic = ctx.DealDamageTo(ctx.HeroMember, Magic(enemy));
        var tank = ctx.DealDamageTo(ctx.Party[1], Magic(enemy));
        var dps = ctx.DealDamageTo(ctx.Party[2], Magic(enemy));
        ctx.Kill(ctx.Party[1]);
        var alone = ctx.DealDamageTo(ctx.HeroMember, Magic(enemy));

        Assert.Equal(934.36, Math.Round(physical.Amount, 2));
        Assert.Equal(923.84, Math.Round(magic.Amount, 2));
        // The tank member's shares have its own auras; the DPS member has its own share too.
        Assert.Equal(300, tank.Amount, 9);
        Assert.Equal(560.68, Math.Round(dps.Amount, 2));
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
    public void A_Training_Dummys_Pattern_Hit_Takes_Each_Member_Term_Once()
    {
        // A pattern's amount is unmitigated, so a training dummy's hit takes the DPS member's own share and the Helena
        // member's auras as any enemy's hit does: the numbers of A_Helena_Members_Auras_Scale_The_Other_Members_Hits_While_It_Lives.
        var (ctx, _) = HealerFight("Helena");
        var dummy = ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 1_000_000);
        dummy.IsTrainingDummy = true;

        Assert.Equal(560.68, Math.Round(ctx.DealDamageTo(ctx.Party[2], Magic(dummy)).Amount, 2));
        Assert.Equal(923.84, Math.Round(ctx.DealDamageTo(ctx.HeroMember, Magic(dummy)).Amount, 2));
        Assert.Equal(300, ctx.DealDamageTo(ctx.Party[1], Magic(dummy)).Amount, 9);
    }
}
