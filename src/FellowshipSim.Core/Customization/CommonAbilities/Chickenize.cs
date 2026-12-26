using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public partial class Chickenize : RelicPower
{
    public const int AbilityId = 1478;
    public const string AbilityName = "Chickenize!";
    public const double CooldownSeconds = 180.0;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public Chickenize(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
