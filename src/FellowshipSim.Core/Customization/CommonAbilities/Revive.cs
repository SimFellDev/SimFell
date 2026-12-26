using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public partial class Revive : RelicPower
{
    public const int AbilityId = 22;
    public const string AbilityName = "Revive";
    public const double CastTimeSeconds = 2.0;
    public const double CooldownSeconds = 300.0;

    public const double HealthShare = 0.4;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public Revive(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        CastTime = SimTime.FromSeconds(CastTimeSeconds);
        TargetKind = AbilityTargetKind.DeadMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (ctx.Revive(CastTargetMember(ctx), Tuned.HealthShare)) TriggerCooldown(ctx);
    }
}
