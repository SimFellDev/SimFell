namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class WidowsBite : MaraAbility
{
    public const double RightHandCoefficient = 1.452;
    public const double LeftHandCoefficient = 1.08;

    public event Action<SimulationContext, EnemyTarget>? Struck;

    public override double NetEnergyCost => EnergyCost - Tuned.EnergyGain;

    private double LeftHandShare => BaseCoefficient > 0 ? Tuned.LeftHandCoefficient / BaseCoefficient : 0.0;

    public WidowsBite(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().RightHandCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        BreaksStealth = true;
        Hit += (in hit) =>
        {
            if (hit.SimContext is { } ctx) GenerateComboPoints(ctx, hit.IsCrit ? Tuned.ComboPointGainAtCrit : Tuned.ComboPointGain, hit.Target);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var stealthed = Mara.IsStealthed(ctx.CurrentTime);
        TriggerCooldown(ctx);
        Pay(ctx);
        Mara.GainEnergy(Tuned.EnergyGain, ctx);
        DealDamage(ctx, target);
        DealDamage(ctx, target, damageMultiplier: LeftHandShare);
        Struck?.Invoke(ctx, target);
        if (stealthed) Mara.SeethingPoison.ApplyTo(ctx, target);
    }
}
