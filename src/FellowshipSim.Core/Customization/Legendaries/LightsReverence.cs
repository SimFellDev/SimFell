using FellowshipSim.Core.Heroes.Vigour;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 565 (Vigour): Dawnbreaker Orb stops after 2000 units, waits 1.5 seconds and returns, hitting each target
/// again on its way back, and deals 25% more damage and healing (record <c>changes</c>: DamageScale and HealScale
/// MultiplyCompound 1.25 on ability 992 and effects 1310 and 1311; tuning <c>PingPong.MaxDistance</c> 2000,
/// <c>AtPivotWaitTime</c> 1.5, <c>PassiveDamageAndHealScaler</c> 1.25; game-data-authority: the orb clears its hit list at the
/// turn). Each of the 24 Vigour slices of the patch has it.
/// </summary>
public partial class LightsReverence : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Vigour vigour) return;
        vigour.DawnbreakerOrb.ReturnPass = true;
        vigour.DawnbreakerOrb.PowerMultipliers.Add(_ => Constants.PingPongPassiveDamageAndHealScaler);
    }
}
