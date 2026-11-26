namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 622: "While Fleeting Hour is active on you, Temporal Barrage is empowered. When targeting an enemy, Temporal Barrage
/// deals 80% more damage to your primary target and causes additional bolts to hit up to 2 enemies near the target for 50% of
/// the power. When targeting an ally, each bolt of Temporal Barrage cleanses the target of 3% Stagger." During Fleeting Hour:
/// a bolt on the target times <c>Constants.EmpoweredDamageMultiplier</c>, up to <c>Constants.EmpoweredCleaveMaxAdditionalTargets</c>
/// enemies near it at <c>Constants.EmpoweredCleaveDamageMultiplier</c> with <c>Constants.EmpoweredCleaveResourceGainPerAdditionalTarget</c>
/// Chrona each, and a heal bolt cleanses <c>Constants.EmpoweredStaggerRemovalInPercentage</c> of the member's Stagger.
/// UNVERIFIED: no slice has the talent.
/// </summary>
public partial class ParadoxicalTwist : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var barrage = aeona.TemporalBarrage;
        var hour = aeona.FleetingHour;
        barrage.PrimaryMultiplier = now => hour.IsActive(now) ? Constants.EmpoweredDamageMultiplier : 1.0;
        barrage.CleaveTargets = now => hour.IsActive(now) ? Constants.EmpoweredCleaveMaxAdditionalTargets : 0;
        barrage.CleaveMultiplier = Constants.EmpoweredCleaveDamageMultiplier;
        barrage.CleaveChrona = Constants.EmpoweredCleaveResourceGainPerAdditionalTarget;
        barrage.HealedBolt += (ctx, member) =>
        {
            if (hour.IsActive(ctx.CurrentTime))
                aeona.DeferredFate.Cleanse(member, Constants.EmpoweredStaggerRemovalInPercentage * aeona.DeferredFate.StaggerOf(member));
        };
    }
}
