namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 31: "Your Heart Bloom has 2 charges but only accumulates 8% of all Flutterfly Healing. Heart Bloom gains Cooldown
/// Acceleration equal to your Haste." Combat logs: each pulse at 0.0800 of the Flutterfly Healing since the cast
/// (mThk4v1f8WGbBd7Q fight 1, v8rhNxVc3PwDqzBA fight 4).
/// </summary>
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
