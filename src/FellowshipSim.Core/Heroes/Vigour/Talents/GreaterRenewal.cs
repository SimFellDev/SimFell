using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 656: "Your Rune of Renewal's initial heal is increased by 100% when healing an ally that already has Rune of
/// Renewal active on them." Tuning <c>SingleTargetChargedHot.DirectHealBonusWhenBuffed</c> 2 (HealScale MultiplyCompound).
/// Combat logs (1cAfr4DvZKzMqV76 fight 10): 11,330 on a member with the rune @ 24.354 against 3,005 at 0.6 power on one
/// without it @ 1.472.
/// </summary>
public partial class GreaterRenewal : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Vigour)hero).RuneOfRenewal.RenewedHealMultiplier = Constants.SingleTargetChargedHotDirectHealBonusWhenBuffed;
}
