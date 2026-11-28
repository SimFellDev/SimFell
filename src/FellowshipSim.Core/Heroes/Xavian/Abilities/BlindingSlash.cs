namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

/// <summary>
/// Ability 1858: "Your sword is infused with the light of sun power as you slash at target enemy, dealing physical damage
/// to them and other enemies near it. You apply 1 stack of Blind to enemies hit by Blinding Slash for up to 8 seconds,
/// causing their Auto Attacks to have an additional +20% chance to be Parried by you. ... Blinding Slash has a 15% chance
/// to grant you 1 stack of Swift Reprieval."
/// </summary>
public partial class BlindingSlash : XavianAbility
{
    public const string ProcKey = "blinding_slash_swift_reprieval";

    /// <summary>
    /// Effect 2555 "Blinded", up to 2 stacks (AggregateBySource): each stack gives Xavian Parry chance
    /// (<see cref="Xavian.BlindedParry"/>), and each Parry takes one off the attacker.
    /// </summary>
    public const int BlindedEffectId = 2555;
    /// <summary>
    /// Effect 2555's duration: ScalableFloat Value 100 × row 8 (the export and the tooltip give the row's 8 alone). Combat logs
    /// (1cAfr4DvZKzMqV76 fight 10, qrdKLXWa4yR81gHk fight 2, d1LvbCpBWXRM8Hcm fight 14, b649dhNptyW132Tm fight 5, YC861NTRgLbmw4Qa
    /// fight 31): all 1,809 applications have a duration of 800,000 ms.
    /// </summary>
    public const double BlindedSeconds = 800.0;
    public const int BlindedMaxStacks = 2;
    public static readonly AuraDef Blinded = AuraDef.Effect("Blinded", BlindedEffectId, BlindedSeconds, BlindedMaxStacks);

    public BlindingSlash(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = Constants.DamageScalingTargetCountThreshold;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var enemies = Area(ctx, target);
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        DealToEach(ctx, struck, Constants.DamageScalingTargetCountThreshold);
        for (int i = 0; i < struck.Count; i++) struck[i].Auras.Apply(Blinded, ctx.CurrentTime);
        if (ctx.Outcomes.RollProc(ProcKey, Constants.ResourceProcChance, ctx)) Xavian.GrantSwiftReprieval(ctx);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
