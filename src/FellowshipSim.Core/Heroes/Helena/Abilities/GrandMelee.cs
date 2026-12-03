namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class GrandMelee : HelenaAbility
{
    public const int FriendlyAuraEffectId = 2205;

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
