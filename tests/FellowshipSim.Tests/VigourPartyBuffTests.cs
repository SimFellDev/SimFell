using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// Vigour's auras on a followed tank in a replay: Lightshaper's Ward, Ceremony of Light and Residual Luminosity come from the
/// catalogue of other players' auras. Prvc4XmbdHBaVRKy fight 12 (Cithrel's Fall) is a Helena fight with a Vigour healer whose
/// auras are on her.
/// </summary>
public class VigourPartyBuffTests
{
    [Theory]
    [InlineData(1001342, 0.8)]
    [InlineData(1002278, 0.9)]
    [InlineData(1002838, 0.95)]
    public void Each_Aura_Multiplies_A_Tanks_Hit(int logId, double factor)
    {
        var buff = PartyBuffs.Find(logId);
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

        Assert.Equal(factor, with / without, 6);
    }
}
