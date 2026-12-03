using FellowshipSim.Core.Customization.Augmentations;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public abstract class ProtectiveEnchant : Augmentation
{
    public const int MaxPerBuild = 3;

    public override void Bind(Hero hero) { }
}
