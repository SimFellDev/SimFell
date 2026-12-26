using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public partial class MakingCamp : Ability
{
    public const int AbilityId = 959;
    public const string AbilityName = "Making Camp";
    public const double CastTimeSeconds = 2.0;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public MakingCamp(Hero owner) : base(owner, AbilityId, AbilityName)
    {
        CastTime = SimTime.FromSeconds(CastTimeSeconds);
        CastTimeScalesWithHaste = false;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
