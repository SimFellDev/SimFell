namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public class DoublePalmStrike : MeikoFinisher
{
    public const int AbilityId = 1105;
    public const string AbilityName = "Double Palm Strike";
    public const double Coefficient = 12.532;

    public const int BuffEffectId = 1534;
    public const double MagicDamageTaken = 0.75;
    public const double ParryChanceIncrease = 0.05;
    public const double BuffSeconds = 30;

    public static readonly AuraDef Buff = AuraDef.Effect("Spirited Strikes", BuffEffectId, BuffSeconds,
        modifiers: [StatModifier.More(StatType.MagicalIncomingDamageMultiplier, MagicDamageTaken), StatModifier.Add(StatType.ParryChance, ParryChanceIncrease)]);

    public event Action<SimulationContext, EnemyTarget>? Striking;

    public DoublePalmStrike(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Core, Technique.Palm, Technique.Kick)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        Striking?.Invoke(ctx, target);
        DealDamage(ctx, target);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
