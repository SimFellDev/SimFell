namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class InBloom : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Sylvie)hero).HeartBloom.PulseFactor = pulse => pulse < Constants.IncreasedEarlyPulsesNumberOfPulses ? Constants.IncreasedEarlyPulsesHealScale : 1.0;
}
