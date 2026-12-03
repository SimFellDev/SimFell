namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class ReignInBlood : GundeAbility
{
    public const int BuffEffectId = 3241;

    public static readonly AuraDef Buff = AuraDef.Effect("Reign in Blood", BuffEffectId, AbilityDuration);

    public double ShareBonus { get; set; } = Constants.BonusDotDamage;

    public ReignInBlood(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        owner.RendShareBonuses.Add(now => owner.Auras.HasAura(Buff, now) ? ShareBonus : 0.0);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Gunde.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
