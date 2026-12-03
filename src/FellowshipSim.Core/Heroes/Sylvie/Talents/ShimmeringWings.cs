namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class ShimmeringWings : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        sylvie.FluttercallHeal.HealMultipliers.Add((member, _) =>
            sylvie.RestoreLife.HasHot(member) ? Constants.IncreaseHealingToSimplePinkFlutterflyHealScaler : 1.0);
    }
}
