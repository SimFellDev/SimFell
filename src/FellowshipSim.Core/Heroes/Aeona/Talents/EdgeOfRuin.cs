namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 555: "Your Fleeting Hour causes all enemies with Echoes of Ruin to languish in ruin, instantly taking damage equal
/// to a full duration of Echoes of Ruin. Damage is reduced beyond 3 targets." At each Fleeting Hour, a hit of effect 3152
/// (preset HeroMagicalOT) on each enemy with Echoes of Ruin's damage over time: <c>Constants.IntellectCoefficient</c> ×
/// <see cref="TalentDuration"/> / its period, times sqrt(3/N) beyond
/// <c>Constants.InstantSelfBuffDetonateAllActiveDotsTargetCountDamageThreshold</c> enemies. UNVERIFIED: no slice has the
/// talent, and its relay.
/// </summary>
public partial class EdgeOfRuin : Talent
{
    public const int EffectId = 3152;

    public override string Name => TalentName;
    public override int Id => TalentId;

    private sealed class Ruin : Abilities.AeonaAbility
    {
        public Ruin(Aeona owner, double coefficient) : base(owner, LogIds.Effect(EffectId), TalentName) => BaseCoefficient = coefficient;

        public void Strike(SimulationContext ctx, EnemyTarget target, double multiplier) => DealDamage(ctx, target, multiplier);

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var splinters = aeona.EchoesOfRuin.Splinters;
        var ruin = new Ruin(aeona, Constants.IntellectCoefficient);
        double ticks = TalentDuration / splinters.PeriodSeconds;
        aeona.FleetingHour.Cast += ctx =>
        {
            var struck = splinters.Targets(ctx).ToList();
            double threshold = Constants.InstantSelfBuffDetonateAllActiveDotsTargetCountDamageThreshold;
            double falloff = struck.Count > threshold ? Math.Sqrt(threshold / struck.Count) : 1.0;
            foreach (var enemy in struck) ruin.Strike(ctx, enemy, ticks * falloff);
        };
    }
}
