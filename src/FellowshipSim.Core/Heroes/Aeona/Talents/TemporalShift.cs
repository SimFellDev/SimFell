namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 590: "While channeling Temporal Barrage, each tick grants a benefit to Fleeting Hour. While Fleeting Hour is
/// active, its duration is extended by 0.3 seconds. While Fleeting Hour is on cooldown, its cooldown is reduced by 0.3
/// seconds." UNVERIFIED: no slice has the talent.
/// </summary>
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
