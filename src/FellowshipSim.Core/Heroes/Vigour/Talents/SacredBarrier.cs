namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class SacredBarrier : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Vigour)hero).LuminousBarrier.SetCharges(Constants.SingleTargetAbsorbTalentSingleTargetAbsorbChargesMaxCharges);
}
