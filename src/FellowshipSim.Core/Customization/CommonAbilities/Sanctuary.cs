using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public partial class Sanctuary : RelicPower
{
    public const int AbilityId = 186;
    public const string AbilityName = "Sanctuary";
    public const int BuffEffectId = 157;

    public const double CooldownSeconds = 180.0;

    public const double BuffSeconds = 15.0;

    public const double IncomingDamageMultiplier = 0.85;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().BuffSeconds,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomingDamageMultiplier)));

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public Sanctuary(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Party;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        foreach (var member in ctx.Party)
        {
            if (!member.Health.IsDead) member.Actor.Auras.Apply(Buff, ctx.CurrentTime);
        }
    }
}
