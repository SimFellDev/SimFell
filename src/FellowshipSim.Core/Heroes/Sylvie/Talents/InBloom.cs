namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>Talent 663: "The first four pulses of Heart Bloom have 50% increased healing."</summary>
public partial class InBloom : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Sylvie)hero).HeartBloom.PulseFactor = pulse => pulse < Constants.IncreasedEarlyPulsesNumberOfPulses ? Constants.IncreasedEarlyPulsesHealScale : 1.0;
}
