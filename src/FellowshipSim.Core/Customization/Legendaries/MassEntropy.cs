using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class MassEntropy : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Aeona aeona) return;
        aeona.EntropysClaim.SetCharges(Constants.ChargedMaxCharges);
        aeona.EntropysClaim.BonusDurationSeconds += Constants.ChargedAdditionalDuration;
    }
}
