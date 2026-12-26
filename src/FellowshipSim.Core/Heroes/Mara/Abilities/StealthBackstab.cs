namespace FellowshipSim.Core.Heroes.Mara.Abilities;

[Ability(2308)]
public partial class StealthBackstab
{
    public new const string AbilityName = "Stealth Backstab";
    public const double StealthComboPoints = 6;

    public StealthBackstab(Mara owner) : base(owner, AbilityId, AbilityName)
    {
        RequiresStealth = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        base.Execute(ctx, target);
        Mara.CausticPoison.Strike(ctx, target);
        GenerateComboPoints(ctx, Tuned.StealthComboPoints, target);
    }
}
