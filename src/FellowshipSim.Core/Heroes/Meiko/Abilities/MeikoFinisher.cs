namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public abstract class MeikoFinisher : MeikoAbility
{
    protected MeikoFinisher(Meiko owner, int id, string name, AbilityCategory category, Technique first, Technique second)
        : base(owner, id, name, category)
    {
        First = first;
        Second = second;
        IgnoresGcd = true;
    }

    public Technique First { get; }

    public Technique Second { get; }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (!Meiko.HasCombo(First, Second))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs the combo {First} then {Second}" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Meiko.ClearCombo(ctx);
        Strike(ctx, target);
        Meiko.RaiseFinished(ctx, this, target);
    }

    protected abstract void Strike(SimulationContext ctx, EnemyTarget target);
}
