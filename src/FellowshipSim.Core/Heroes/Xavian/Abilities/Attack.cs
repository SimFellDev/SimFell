namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class Attack : XavianAbility
{
    public const double AvoidChance = 0.083;
    public static readonly ProcKey AvoidedProcKey = ProcKey.Of("xavian_attack_avoided");

    public Attack(Xavian owner) : base(owner, AbilityId, AbilityName)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(tuned.SwingTimer, scalesWithHaste: true);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IsAutoAttack = true;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is not { IsSleeping: false }) return;
        var avoided = ctx.Outcomes.RollProc(AvoidedProcKey, Tuned.AvoidChance, ctx, target);
        DealDamage(ctx, target, avoided ? 0.0 : 1.0, canCrit: !avoided);
    }
}
