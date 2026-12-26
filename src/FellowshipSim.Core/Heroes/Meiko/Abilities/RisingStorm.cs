using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class RisingStorm : MeikoFinisher
{
    public const int AbilityId = 1103;
    public const string AbilityName = "Rising Storm";
    public const double Coefficient = 2.4256;
    public const double TargetThreshold = 5;
    public const int StormfallEffectId = 1530;
    public const int StormfallCharges = 2;

    public static readonly AuraDef Stormfall = AuraDef.Tuned(t => AuraDef.Effect("Stormfall", StormfallEffectId,
        maxStacks: t.Of<Tuning>().StormfallCharges));

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public RisingStorm(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Core, Technique.Kick, Technique.Palm)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
        AoeTargetThreshold = Tunings.Of<Tuning>().TargetThreshold;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        DealAoeDamage(ctx, ctx.ActiveEnemies.Count == 0 ? [target] : ctx.ActiveEnemies);
        Owner.Auras.Apply(Stormfall, ctx.CurrentTime, Tuned.StormfallCharges);
    }
}
