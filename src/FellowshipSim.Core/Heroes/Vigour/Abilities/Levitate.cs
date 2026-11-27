namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 1003: "Your movement speed is increased by 70% for 5 seconds and you take 40% reduced Area of Effect damage for
/// the duration. Can be used during Global Cooldown and while Casting or Channeling." 2 charges of 60 s, 18 Mana. The sim has
/// no movement and no area damage term, so a cast spends its Mana and applies its buff.
/// </summary>
public partial class Levitate : VigourAbility
{
    /// <summary>Effect 1343 "Levitate": 5 seconds.</summary>
    public const int BuffEffectId = 1343;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration);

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
