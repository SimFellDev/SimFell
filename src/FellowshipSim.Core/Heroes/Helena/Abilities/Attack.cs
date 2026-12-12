namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class Attack : HelenaAbility
{
    public const double SwingSeconds = 2.5;

    public const double AvoidChance = 0.09;
    public static readonly ProcKey AvoidedProcKey = ProcKey.Of("helena_attack_avoided");

    public Attack(Helena owner) : base(owner, AbilityId, AbilityName)
    {
        BaseCoefficient = Constants.StrengthCoefficient;
        SetCooldown(SwingSeconds, scalesWithHaste: true);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IsAutoAttack = true;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is not { IsSleeping: false }) return;
        var avoided = ctx.Outcomes.RollProc(AvoidedProcKey, AvoidChance, ctx, target);
        DealDamage(ctx, target, avoided ? 0.0 : 1.0, canCrit: !avoided);
    }
}
