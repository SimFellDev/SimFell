namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class FlowerPower : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var bloom = ((Sylvie)hero).HeartBloom;
        bloom.StoreScalar = Tuned.ChargesAccumulatedHealScaler;
        bloom.WithCharges(Tuned.ChargesMaxCharges);
    }
}
