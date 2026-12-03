namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class SuperiorSerration : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) => ((Gunde)hero).SerratedEdgeShare += Constants.AddedTransferDotTransferBonus;
}
