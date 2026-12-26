namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class ReignInBlood : GundeAbility
{
    public const int BuffEffectId = 3241;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Reign in Blood", BuffEffectId,
        t.Of<Tuning>().AbilityDuration));

    public double ShareBonus { get; set; }

    public ReignInBlood(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ShareBonus = Tunings.Of<Tuning>().BonusDotDamage;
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
