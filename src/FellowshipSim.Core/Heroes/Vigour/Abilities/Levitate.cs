namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 1003: "Your movement speed is increased by 70% for 5 seconds and you take 40% reduced Area of Effect damage for
/// the duration. Can be used during Global Cooldown and while Casting or Channeling." 2 charges of 60 s, 18 Mana. The sim has
/// no movement: a cast spends its Mana and applies its buff.
/// </summary>
public partial class Levitate : VigourAbility
{
    /// <summary>
    /// Effect 1343 "Levitate": 5 seconds, Avoidance Additive 0.4 (tuning <c>AvoidanceIncrease</c>). The damage-taken formula
    /// applies Avoidance to a hit with the Avoidance flag (the area presets). UNVERIFIED: no log check of the hits under it.
    /// </summary>
    public const int BuffEffectId = 1343;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.Add(StatType.Avoidance, Constants.AvoidanceIncrease));

    /// <summary>Raised as a cast resolves (Ascending Avatar).</summary>
    public event Action<SimulationContext>? Levitated;

    public Levitate(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges);
        ManaCost = AbilityCost;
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
