namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class MaidenOfDeath : MaraAbility
{
    public const int BuffEffectId = 2194;
    public const double BuffDamage = 1.2;
    public const double ComboPointsPerGenerator = 6;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Maiden of Death", BuffEffectId, t.Of<Tuning>().AbilityDuration));

    public Func<EnemyTarget, double> DamageAgainst { get; set; }

    public MaidenOfDeath(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        DamageAgainst = _ => Tuned.BuffDamage;
        owner.EnergyRegenMultipliers.Add(now => owner.Auras.HasAura(Buff, now) ? Tuned.EnergyGainMultiplier : 1.0);
        owner.TargetDamageMultipliers.Add((enemy, now) => owner.Auras.HasAura(Buff, now) ? DamageAgainst(enemy) : 1.0);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Mara.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
