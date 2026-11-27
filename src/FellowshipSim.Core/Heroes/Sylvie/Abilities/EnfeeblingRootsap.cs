namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1047: "Command one of your Prickly Vines to Enfeeble target enemy, reducing all damage that enemy deals by 20% for
/// 10 seconds. Can be used during Global Cooldown. The Prickly Vine withers upon completing it's cast of Enfeebling Rootsap."
/// 45 s, 77 Mana. The debuff is effect 2232 (DamageScale MultiplyCompound 0.8, 10 s). The vine casts it for
/// <c>TurretChannelDuration</c> 10 s with no throw, and withers at the end of the cast (<see cref="PricklyVine.Command"/>).
/// Combat logs: the debuff 1002232 is 10.03 s (xkGbdm8aNDwTcgjF fight 17, applied at 64.540 and removed at 74.565).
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
        if (Sylvie.Garden.UncommandedVines(ctx.CurrentTime) == 0)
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
        Sylvie.PricklyVine.Command(ctx, Constants.TurretChannelDuration);
        target.Auras.Apply(Debuff, ctx.CurrentTime);
    }
}
