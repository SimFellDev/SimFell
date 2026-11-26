namespace FellowshipSim.Core.Customization.CommonAbilities;

/// <summary>
/// Ability 1952 (a relic ability): "Grants 30% Damage Reduction to yourself for 9 seconds. Can be used during Global
/// Cooldown." Effect 2715 "Obsidian Skin" has the modifier IncomingDamageMultiplier MultiplyCompound 0.7 (codex records of
/// ability 1952 and effect 2715, build 26320967). It ends at the hero's death (effect tag EffectLogic.RemoveOnDeath). No damage.
/// </summary>
public class ObsidianSkin : RelicPower
{
    public const int AbilityId = 1952;
    public const string AbilityName = "Obsidian Skin";
    public const int BuffEffectId = 2715;

    /// <summary>Codex record of ability 1952: <c>cooldown</c> 60.</summary>
    public const double CooldownSeconds = 60.0;

    /// <summary>Codex record of effect 2715: <c>duration</c> 9.</summary>
    public const double BuffSeconds = 9.0;

    /// <summary>Codex record of effect 2715: modifier IncomingDamageMultiplier MultiplyCompound <c>value</c> 0.7.</summary>
    public const double IncomingDamageMultiplier = 0.7;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, BuffSeconds,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, IncomingDamageMultiplier));

    public ObsidianSkin(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Hero;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
