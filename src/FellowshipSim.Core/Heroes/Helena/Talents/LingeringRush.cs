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
            sweepingStrike.BloodRallyBuff = hero.Tunings.Aura(SweepingStrike.BloodRally).WithDuration(Tuned.ImprovedHealDuration);
            sweepingStrike.BloodRallyHealShare = Tuned.ImprovedHealPercentOfMaxHealth;
        }
    }
}
