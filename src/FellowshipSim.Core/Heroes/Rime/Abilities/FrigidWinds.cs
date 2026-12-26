namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class FrigidWinds : RimeAbility
{
    public const int DebuffEffectId = 1385;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, DebuffEffectId, t.Of<Tuning>().DebuffDuration));

    public FrigidWinds(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        target?.Auras.Apply(Debuff, ctx.CurrentTime);
        TriggerCooldown(ctx);
    }
}
