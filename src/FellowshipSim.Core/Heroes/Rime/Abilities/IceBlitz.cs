using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class IceBlitz : RimeAbility
{
    public const int BuffEffectId = 1397;
    public const double BuffDamage = 1.2;
    public const double ExtensionPerSwallowSeconds = 0.1;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Ice Blitz", BuffEffectId, t.Of<Tuning>().BuffDuration,
        modifiers: StatModifier.More(StatType.DamageScale, t.Of<Tuning>().BuffDamage)));

    public IceBlitz(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Rime.Auras.Apply(Buff, ctx.CurrentTime);
        TriggerCooldown(ctx);
    }

    public override void Connect()
    {
        var swallows = new FrostSwallows?[] { Rime.GetAbility<FrostSwallows>(), Rime.GetAbility<FlightOfTheNavir>()?.Swallows };
        foreach (var frostSwallows in swallows.OfType<FrostSwallows>())
        {
            frostSwallows.Hit += (in _) => Rime.Auras.Extend(Buff, SimTime.FromSeconds(Tuned.ExtensionPerSwallowSeconds));
        }
    }
}
