namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class FrostWard : RimeAbility
{
    public const int BuffEffectId = 1379;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomingDamageScaler)));

    public double BonusDurationSeconds { get; set; }

    public FrostWard(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Rime.Auras.Apply(BonusDurationSeconds > 0 ? Tunings.Aura(Buff).WithDuration(Tuned.AbilityDuration + BonusDurationSeconds) : Buff, ctx.CurrentTime);
        TriggerCooldown(ctx);
    }
}
