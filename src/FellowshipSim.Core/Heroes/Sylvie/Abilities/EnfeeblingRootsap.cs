namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class EnfeeblingRootsap : SylvieAbility
{
    public const int DebuffEffectId = 2232;

    public static readonly AuraDef Debuff = AuraDef.Effect(AbilityName, DebuffEffectId, Constants.TurretChannelDuration,
        modifiers: StatModifier.More(StatType.DamageScale, Constants.DebuffOutgoingDamageScale));

    public EnfeeblingRootsap(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
        UsableDuringGcd = true;
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Sylvie.Garden.UncommandedVines(ctx.CurrentTime) == 0)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a Prickly Vine" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Sylvie.PricklyVine.Command(ctx, Constants.TurretChannelDuration);
        target.Auras.Apply(Debuff, ctx.CurrentTime);
    }
}
