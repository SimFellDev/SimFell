namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1047: "Command one of your Prickly Vines to Enfeeble target enemy, reducing all damage that enemy deals by 20% for
/// 10 seconds. Can be used during Global Cooldown. The Prickly Vine withers upon completing it's cast of Enfeebling Rootsap."
/// 45 s, 77 Mana. The debuff is effect 2232 (DamageScale MultiplyCompound 0.8, 10 s). UNVERIFIED: the vine's own throws stop.
/// </summary>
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

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Sylvie.Garden.Vines(ctx.CurrentTime) == 0)
        {
            reason = explain ? $"{Name} needs a Prickly Vine" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Sylvie.Garden.RemoveVine(ctx.CurrentTime);
        target.Auras.Apply(Debuff, ctx.CurrentTime);
    }
}
