using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class GreaterRenewal : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Vigour)hero).RuneOfRenewal.RenewedHealMultiplier = Constants.SingleTargetChargedHotDirectHealBonusWhenBuffed;
}
