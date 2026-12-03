using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class LingeringRush : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<SweepingStrike>() is { } sweepingStrike)
        {
            sweepingStrike.BloodRallyBuff = SweepingStrike.BloodRally.WithDuration(Constants.ImprovedHealDuration);
            sweepingStrike.BloodRallyHealShare = Constants.ImprovedHealPercentOfMaxHealth;
        }
    }
}
