using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 649: "Your Sweeping Strike's Blood Rally lasts an additional 6 seconds, but its healing is reduced to 4% of your
/// maximum health every 1 second." Tuning <c>ImprovedHeal.Duration</c> 12 and <c>ImprovedHeal.PercentOfMaxHealth</c> 0.04.
/// </summary>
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
