namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public class ShatterEarthQuake : MeikoAbility
{
    public const int EffectId = 1556;
    public const string QuakeName = "Shatter Earth (quake)";
    public const double Coefficient = 1.42;
    public const double DurationSeconds = 5.3;
    public const double PeriodSeconds = 1.0;

    public ShatterEarthQuake(Meiko owner) : base(owner, LogIds.Effect(EffectId), QuakeName)
    {
        BaseCoefficient = Coefficient;
        DamageLogId = LogIds.Effect(EffectId);
    }

    public void Begin(SimulationContext ctx, IReadOnlyList<EnemyTarget> struck)
    {
        foreach (var enemy in struck)
        {
            PeriodicEffect.BeginHasted(ctx, Owner, Name, DurationSeconds, PeriodSeconds, tickOnStart: false, partialFinalTick: false,
                onTick: (c, _) =>
                {
                    if (enemy is { IsSleeping: false } && c.ActiveEnemies.Contains(enemy)) DealDamage(c, enemy);
                },
                damageLogId: DamageLogId, target: enemy);
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
