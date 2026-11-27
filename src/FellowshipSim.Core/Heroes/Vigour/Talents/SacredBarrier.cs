namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 566: "Your Luminous Barrier has 2 charges and gains Cooldown Acceleration equal to your Haste." Tuning
/// <c>SingleTargetAbsorb.Talent.SingleTargetAbsorbCharges.MaxCharges</c> 2.
/// </summary>
public partial class SacredBarrier : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Vigour)hero).LuminousBarrier.SetCharges(Constants.SingleTargetAbsorbTalentSingleTargetAbsorbChargesMaxCharges);
}
