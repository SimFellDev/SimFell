namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class HiddenTrail : SylvieAbility
{
    public const int BuffEffectId = 1470;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().BuffDuration));

    public HiddenTrail(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        SetCooldown(AbilityCooldown);
        UsableDuringGcd = true;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
