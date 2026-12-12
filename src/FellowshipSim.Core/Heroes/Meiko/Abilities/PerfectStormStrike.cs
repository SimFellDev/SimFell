namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public class PerfectStormStrike : MeikoAbility
{
    public const int AbilityId = 2310;
    public const string AbilityName = "Perfect Storm";

    public PerfectStormStrike(Meiko owner) : base(owner, AbilityId, AbilityName)
    {
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} is dealt by the Perfect Storm talent" : null);
        return false;
    }
}
