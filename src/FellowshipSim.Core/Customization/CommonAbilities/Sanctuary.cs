namespace FellowshipSim.Core.Customization.CommonAbilities;

/// <summary>
/// Ability 186 (a relic ability): "Grants 15% Damage Reduction to yourself and nearby allies for 15 seconds. Can be used
/// during Global Cooldown." Effect 157 "Sanctuary" has the modifier IncomingDamageMultiplier MultiplyCompound 0.85 (codex
/// records of ability 186 and effect 157, build 26320967). Every living member of the party gets it: the party stands inside
/// the ability's range of 4000. The effect ends at a member's death (effect tag EffectLogic.RemoveOnDeath). No damage.
/// </summary>
public class Sanctuary : RelicPower
{
    public const int AbilityId = 186;
    public const string AbilityName = "Sanctuary";
    public const int BuffEffectId = 157;

    /// <summary>Codex record of ability 186: <c>cooldown</c> 180.</summary>
    public const double CooldownSeconds = 180.0;

    /// <summary>Codex record of effect 157: <c>duration</c> 15.</summary>
    public const double BuffSeconds = 15.0;

    /// <summary>Codex record of effect 157: modifier IncomingDamageMultiplier MultiplyCompound <c>value</c> 0.85.</summary>
    public const double IncomingDamageMultiplier = 0.85;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, BuffSeconds,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, IncomingDamageMultiplier));

    public Sanctuary(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Party;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        foreach (var member in ctx.Party)
        {
            if (!member.Health.IsDead) member.Actor.Auras.Apply(Buff, ctx.CurrentTime);
        }
    }
}
