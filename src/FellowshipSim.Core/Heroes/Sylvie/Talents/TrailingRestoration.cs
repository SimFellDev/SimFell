namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>Talent 172: "The duration of your Fluttercall: Restore Life is increased by 9 seconds." 15 to 24 s.</summary>
public partial class TrailingRestoration : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Sylvie)hero).RestoreLife.HotSeconds += Constants.PinkButterflyDoubleTalentIncreasedHotDurationAdditionalSeconds;
}
