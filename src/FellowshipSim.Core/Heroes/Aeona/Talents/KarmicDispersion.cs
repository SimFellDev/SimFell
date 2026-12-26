namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class KarmicDispersion : Talent
{
    public const double MassRelayShare = 0.5;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) => ((Aeona)hero).EntropysClaim.MassRelayShare = Tuned.MassRelayShare;
}
