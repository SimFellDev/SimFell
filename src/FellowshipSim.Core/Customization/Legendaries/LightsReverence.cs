using FellowshipSim.Core.Heroes.Vigour;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class LightsReverence : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Vigour vigour) return;
        vigour.DawnbreakerOrb.ReturnPass = true;
        vigour.DawnbreakerOrb.PowerMultipliers.Add(_ => Constants.PingPongPassiveDamageAndHealScaler);
    }
}
