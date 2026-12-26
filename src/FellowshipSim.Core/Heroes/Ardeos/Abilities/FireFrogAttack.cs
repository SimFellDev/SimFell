using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed partial class FireFrogAttack : Ability
{
    public const int DamageEffectId = 1827;
    public const string AttackName = "Fire Frogs";
    public const double Coefficient = 0.863052;
    public const double DotFractionOfHit = 1.0;

    public FireFrogsDot Dot { get; }

    public double DotFraction { get; set; }

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public FireFrogAttack(Ardeos owner) : base(owner, LogIds.Effect(DamageEffectId), AttackName)
    {
        BaseCoefficient = Coefficient;
        DotFraction = Tunings.Of<Tuning>().DotFractionOfHit;
        Dot = new FireFrogsDot(owner);
        Hit += (in DamageContext hit) =>
        {
            if (hit.Target != null && hit.SimContext != null && hit.Amount > 0)
            {
                owner.Dots.Apply(hit.SimContext, Dot, hit.Target, pool: hit.Amount * DotFraction);
            }
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
