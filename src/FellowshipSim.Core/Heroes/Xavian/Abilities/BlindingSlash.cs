namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class BlindingSlash : XavianAbility
{
    public static readonly ProcKey ProcKey = ProcKey.Of("blinding_slash_swift_reprieval");

    public const int BlindedEffectId = 2555;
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
        for (var i = 0; i < struck.Count; i++) struck[i].Auras.Apply(Blinded, ctx.CurrentTime);
        if (ctx.Outcomes.RollProc(ProcKey, Constants.ResourceProcChance, ctx)) Xavian.GrantSwiftReprieval(ctx);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
