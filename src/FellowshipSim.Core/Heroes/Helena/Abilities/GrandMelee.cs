namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class GrandMelee : HelenaAbility
{
    public const int FriendlyAuraEffectId = 2205;

    public static readonly AuraDef FriendlyAura = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, FriendlyAuraEffectId, t.Of<Tuning>().AoeDuration,
        modifiers: StatModifier.Increased(StatType.MagicalIncomingDamageMultiplier, t.Of<Tuning>().FriendlyAuraIncomingMagicDamageScaler)));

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
