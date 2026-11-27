namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1071: "Your Movement Speed is increased by 50% for 6 seconds. Upon activating Hidden Trail your threat is reduced
/// by 50% with all enemies. Can be used during Global Cooldown." 30 s, 18 Mana. The buff is effect 1470 (MoveSpeed x1.5,
/// 6 s); the engine has no movement or threat, so the cast spends its Mana and its cooldown and shows the buff.
/// </summary>
public partial class HiddenTrail : SylvieAbility
{
    public const int BuffEffectId = 1470;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.BuffDuration);

    public HiddenTrail(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
        UsableDuringGcd = true;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
