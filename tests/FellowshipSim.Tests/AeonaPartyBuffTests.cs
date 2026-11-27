using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// Aeona's auras on a followed tank in a replay: Resonant Fate's reduction comes from the catalogue of other players' auras.
/// PFtrX9RZJxmv1QfT fight 2 (Cithrel's Fall) is a tank fight with an Aeona healer: her 18 applications of 1003259 are on
/// the party, the tank among them.
/// </summary>
public class AeonaPartyBuffTests
{
    [Fact]
    public void Resonant_Fates_Reduction_Takes_12_Percent_Off_A_Tanks_Hit()
    {
        var buff = PartyBuffs.Find(1003259);
        Assert.NotNull(buff);
        var tank = HeroImporter.Import(new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(tank);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        var member = ctx.HeroMember;
        var hit = new IncomingHit(enemy, 1, "Hit", 1000, DamageSchool.Magic, EffectCalculationFlags.None, false);

        double without = ctx.DealDamageTo(member, hit).Amount;
        member.Health.Set(member.Health.Max, ctx);
        tank.Auras.Apply(buff!.Aura with { Duration = SimTime.Infinite }, ctx.CurrentTime);
        double with = ctx.DealDamageTo(member, hit).Amount;

        Assert.Equal(0.88, ResonantFate.Constants.OverhealToDamageReductionIncomingDamageMultiplier);
        Assert.Equal(0.88, with / without, 6);
    }
}
