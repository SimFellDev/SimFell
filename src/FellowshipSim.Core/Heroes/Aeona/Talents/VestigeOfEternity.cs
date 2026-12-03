namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class VestigeOfEternity : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Aeona)hero).RelayHealMultipliers.Add(_ => Constants.TalentIncreasedDamageToHealingHealMultiplier);
}
