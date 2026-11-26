using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 620: "Your Entropy's Claim now has 2 charges and its duration is increased by 2 seconds."
/// (<c>Constants.ChargedMaxCharges</c>, <c>Constants.ChargedAdditionalDuration</c>.) UNVERIFIED: no slice has it.
/// </summary>
public partial class MassEntropy : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Aeona aeona) return;
        aeona.EntropysClaim.SetCharges(Constants.ChargedMaxCharges);
        aeona.EntropysClaim.BonusDurationSeconds += Constants.ChargedAdditionalDuration;
    }
}
