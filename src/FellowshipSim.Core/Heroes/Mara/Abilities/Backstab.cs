namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class Backstab : MaraAbility
{
    public event Action<SimulationContext, EnemyTarget>? Struck;

    public Backstab(Mara owner) : this(owner, AbilityId, AbilityName)
    {
        UnusableInStealth = true;
    }

    protected Backstab(Mara owner, int id, string name) : base(owner, id, name, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.AgilityCoefficient;
        EnergyCost = tuned.AbilityCost;
        BreaksStealth = true;
        Hit += (in hit) =>
        {
            if (hit.SimContext is { } ctx) GenerateComboPoints(ctx, hit.IsCrit ? Tuned.ComboPointGainAtCrit : Tuned.ComboPointGain, hit.Target);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Pay(ctx);
        DealDamage(ctx, target, damageMultiplier: Tuned.DamageMultiplierBehind);
        Struck?.Invoke(ctx, target);
    }
}
