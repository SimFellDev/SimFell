using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class CausticPoison : MaraAbility
{
    public const int EffectId = 1585;
    public const string EffectName = "Caustic Poison";
    public const double Coefficient = 4.7893;
    public const double CritChance = 1.0;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public CausticPoison(Mara owner) : base(owner, LogIds.Effect(EffectId), EffectName)
    {
        BaseCoefficient = Coefficient;
        CritChanceBonus = Tunings.Of<Tuning>().CritChance;
        HasCreepingDeath = true;
    }

    public void Strike(SimulationContext ctx, EnemyTarget target) => DealDamage(ctx, target);

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
