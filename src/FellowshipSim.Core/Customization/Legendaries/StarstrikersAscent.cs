using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class StarstrikersAscent : Legendary
{
    public static readonly ProcKey ProcKey = ProcKey.Of("starstrikers_ascent");

    public override void Bind(Hero hero)
    {
        if (hero is not Elarion) return;
        hero.OnSpiritRefund += (_, _, ctx) =>
        {
            if (ctx.Outcomes.RollProc(ProcKey, Constants.SpiritProcResetAndBuff, ctx)) ImpendingHeartseeker.Grant(hero, ctx);
        };
    }
}
