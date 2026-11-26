namespace FellowshipSim.Core.Heroes.Helena.Abilities;

/// <summary>
/// Ability 1465: "For the next 10 seconds, Incite all enemies in a large radius around you, forcing them to only use Auto
/// Attacks and only attack you. All allies within the radius of Grand Melee take 20% reduced magic damage while it is
/// active. Can be used during Global Cooldown." Cooldown 150s. The friendly aura is effect 2205 on Helena for the 10 s.
/// </summary>
public partial class GrandMelee : HelenaAbility
{
    /// <summary>The friendly aura's effect (tuning <c>FriendlyAura.IncomingMagicDamageScaler</c> of ability 1465: effect 2205).</summary>
    public const int FriendlyAuraEffectId = 2205;

    /// <summary>
    /// The friendly aura on Helena: magic damage taken × 0.8 (tuning <c>FriendlyAura.IncomingMagicDamageScaler</c>,
    /// MagicalIncomingDamageMultiplier Multiplicitive) for <c>AoeDuration</c> 10 s.
    /// </summary>
    public static readonly AuraDef FriendlyAura = AuraDef.Effect(AbilityName, FriendlyAuraEffectId, Constants.AoeDuration,
        modifiers: StatModifier.Increased(StatType.MagicalIncomingDamageMultiplier, Constants.FriendlyAuraIncomingMagicDamageScaler));

    public GrandMelee(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Helena.Auras.Apply(FriendlyAura, ctx.CurrentTime);
    }
}
