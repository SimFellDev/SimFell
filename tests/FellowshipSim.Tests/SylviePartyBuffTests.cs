using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>Sylvie's auras on another player that change its damage taken, as buffs from another player in a replay.</summary>
public class SylviePartyBuffTests
{
    [Fact]
    public void Sylvies_Damage_Taken_Auras_Are_Party_Buffs()
    {
        var ids = PartyBuffs.All.Select(b => b.Aura.LogId).ToHashSet();
        // Game data: effects 1484, 2468 and 1422, logged as 1001484, 1002468 and 1001422.
        Assert.Contains(1001484, ids);
        Assert.Contains(1002468, ids);
        Assert.Contains(1001422, ids);
    }

    [Fact]
    public void On_The_Followed_Hero_They_Scale_Its_Hits()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500 }));
        var helena = ctx.HeroMember;
        helena.Actor.Auras.Apply(IronleafWard.Buff, SimTime.Zero);
        Assert.Equal(0.8, ctx.MemberStat(helena, StatType.IncomingDamageMultiplier), 9);
        helena.Actor.Auras.Apply(BlueysGambit.OnAlly, SimTime.Zero);
        Assert.Equal(0.76, ctx.MemberStat(helena, StatType.IncomingDamageMultiplier), 9);
        helena.Actor.Auras.Apply(DryadsHaven.Reduction, SimTime.Zero);
        Assert.Equal(0.1, ctx.MemberStat(helena, StatType.MagicDamageReduction), 9);
    }
}
