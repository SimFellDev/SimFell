namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class TemporalShift : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var hour = aeona.FleetingHour;
        aeona.TemporalBarrage.Bolted += ctx =>
        {
            if (hour.IsActive(ctx.CurrentTime)) hour.Extend(ctx, Constants.CooldownReductionDurationIncreaseSeconds);
            else aeona.ReduceCooldown(hour.Name, SimTime.FromSeconds(Constants.CooldownReductionReductionInSeconds), ctx.CurrentTime);
        };
    }
}
