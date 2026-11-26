namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>Talent 170: "The initial heal of your Fluttercall: Restore Life has +50% increased critical strike chance."</summary>
public partial class VerdantRestoration : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Sylvie)hero).RestoreLife.DirectCritChance += Constants.PinkButterflyDoubleTalentIncreasedCriticalStrikeChance;
}
