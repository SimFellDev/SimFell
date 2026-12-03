namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class FlowerPower : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var bloom = ((Sylvie)hero).HeartBloom;
        bloom.StoreScalar = Constants.ChargesAccumulatedHealScaler;
        bloom.WithCharges(Constants.ChargesMaxCharges);
    }
}
