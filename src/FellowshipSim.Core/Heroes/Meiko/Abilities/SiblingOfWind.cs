namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public class SiblingOfWind : MeikoAbility
{
    public const int EffectId = 1548;
    public const string SiblingName = "Sibling of Wind";
    public const double Coefficient = 1.316;
    public const double StrikePeriodSeconds = 0.25;
    public const int Strikes = 80;

    public SiblingOfWind(Meiko owner) : base(owner, LogIds.Effect(EffectId), SiblingName)
    {
        BaseCoefficient = Coefficient;
        DamageLogId = LogIds.Effect(EffectId);
    }

    public void Begin(SimulationContext ctx, EnemyTarget target) =>
        PeriodicEffect.Begin(ctx, Name, (Strikes - 1) * StrikePeriodSeconds, StrikePeriodSeconds, tickOnStart: true, partialFinalTick: false,
            onTick: (c, _) =>
            {
                IReadOnlyList<EnemyTarget> nearby = c.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : c.ActiveEnemies;
                if (c.Outcomes.ChooseTarget(DamageLogId, nearby, c) is { } enemy) DealDamage(c, enemy);
            },
            damageLogId: DamageLogId);

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
