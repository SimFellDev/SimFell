using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public partial class ConjurePortal : RelicPower
{
    public const int AbilityId = 1504;
    public const string AbilityName = "Conjure Portal";
    public const double CooldownSeconds = 120.0;
    public const double GlobalCooldown = 1.5;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public ConjurePortal(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        GlobalCooldownSeconds = Tunings.Of<Tuning>().GlobalCooldown;
        GlobalCooldownScalesWithHaste = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
