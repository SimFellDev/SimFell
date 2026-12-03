namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class TrailingRestoration : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Sylvie)hero).RestoreLife.HotSeconds += Constants.PinkButterflyDoubleTalentIncreasedHotDurationAdditionalSeconds;
}
