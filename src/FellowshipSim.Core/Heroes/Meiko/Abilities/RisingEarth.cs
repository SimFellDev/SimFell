namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public class RisingEarth : MeikoFinisher
{
    public const int AbilityId = 1104;
    public const string AbilityName = "Rising Earth";
    public const double Coefficient = 4.8544;
    public const int EarthfallEffectId = 1532;
    public const int EarthfallCharges = 2;

    public static readonly AuraDef Earthfall = AuraDef.Effect("Earthfall", EarthfallEffectId, maxStacks: EarthfallCharges);

    public RisingEarth(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Core, Technique.Fist, Technique.Palm)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        DealDamage(ctx, target);
        Owner.Auras.Apply(Earthfall, ctx.CurrentTime, EarthfallCharges);
    }
}
