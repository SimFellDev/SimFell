using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class WintersBlessing : RimeAbility
{
    public const int BuffEffectId = 1389;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Winter's Blessing", BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.Add(StatType.Spirit, t.Of<Tuning>().SpiritIncrease)));

    public WintersBlessing(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Rime.Auras.Apply(Buff, ctx.CurrentTime);
        TriggerCooldown(ctx);
    }
}
