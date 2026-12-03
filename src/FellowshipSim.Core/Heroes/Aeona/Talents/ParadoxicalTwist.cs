namespace FellowshipSim.Core.Heroes.Aeona.Talents;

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
