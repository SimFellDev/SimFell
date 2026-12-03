using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheTower : ProtectiveEnchant
{
    public const double ShadowWardBonusSeconds = 4.0;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (hero is Mara mara && mara.GetAbility<ShadowWard>() is { } shadowWard) shadowWard.BonusDurationSeconds += ShadowWardBonusSeconds;
    }
}
