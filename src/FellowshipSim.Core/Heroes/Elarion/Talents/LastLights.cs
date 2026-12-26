namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class LastLights : Talent
{
    public const double HealthThreshold = 0.3;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        hero.TargetCritChanceBonuses.Add((target, _) => target.HealthFraction < Tuned.HealthThreshold ? Tuned.IncreasedCritChanceAtLowHealthAdditionalCritChance : 0.0);
}
