namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class InfernalWave : ArdeosAbility
{
    public const double CindersGained = 40.0;

    public List<Func<CastBonus, double>> CinderMultipliers { get; } = new();

    public List<Func<SimTime, bool>> InstantCastSources { get; } = new();

    public InfernalWave(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().DirectDamageIntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default) =>
        InstantCastSources.Any(instant => instant(now)) ? SimTime.Zero : base.GetAdjustedCastTime(now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var cinders = Tuned.CindersGained;
        if (CurrentCast != null)
        {
            foreach (var multiplier in CinderMultipliers) cinders *= multiplier(CurrentCast);
        }
        Ardeos.GainCinders(cinders, ctx, target);
        if (target != null) DealDamage(ctx, target);
    }
}
