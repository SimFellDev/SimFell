namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class QueensFang : Finisher
{
    private static readonly TallyName CloneTallyName = TallyName.Of(MatriarchMacabre.CloneHitName(AbilityName));

    public QueensFang(Mara owner) : base(owner, AbilityId, AbilityName)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.AgilityCoefficient;
        EnergyCost = tuned.AbilityCost;
    }

    public List<Func<SimulationContext, double>> OwnHitMultipliers { get; } = new();

    protected override void Strike(SimulationContext ctx, EnemyTarget target, int points)
    {
        var multiplier = ComboPointMultiplier(Tuned.DamageMultiplierPerComboPoint, points);
        var clones = Mara.Matriarch.KeepCast(this, ctx, multiplier * CastDamageMultiplier, CurrentCast?.CritChance ?? 0.0);
        var own = 1.0;
        foreach (var hitMultiplier in OwnHitMultipliers) own *= hitMultiplier(ctx);
        DealDamage(ctx, target, damageMultiplier: multiplier * own);
        Mara.Matriarch.Imitate(ctx, 1, (c, _) =>
        {
            if (!target.IsSleeping) DealKeptHit(c, target, Mara.Matriarch.StrikeNumbers(c, clones, target), CloneTallyName);
        });
    }

    public void CloneStrike(SimulationContext ctx, EnemyTarget target, double points, double power) =>
        DealDamage(ctx, target, damageMultiplier: ComboPointMultiplier(Tuned.DamageMultiplierPerComboPoint, points) * power, overrideName: CloneTallyName);
}
