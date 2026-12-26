namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class Levitate : VigourAbility
{
    public const int BuffEffectId = 1343;
    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.Add(StatType.Avoidance, t.Of<Tuning>().AvoidanceIncrease)));

    public event Action<SimulationContext>? Levitated;

    public Levitate(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        Vigour.Auras.Apply(Buff, ctx.CurrentTime);
        Levitated?.Invoke(ctx);
    }
}
