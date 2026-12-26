using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public partial class ObsidianSkin : RelicPower
{
    public const int AbilityId = 1952;
    public const string AbilityName = "Obsidian Skin";
    public const int BuffEffectId = 2715;

    public const double CooldownSeconds = 60.0;

    public const double BuffSeconds = 9.0;

    public const double IncomingDamageMultiplier = 0.7;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().BuffSeconds,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomingDamageMultiplier)));

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public ObsidianSkin(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Hero;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
