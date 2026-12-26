namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class SahrilsAegis : Ability
{
    public const double TargetThreshold = 1;
    public const int ShieldEffectId = 77;

    public static readonly AuraDef Shield = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, ShieldEffectId, t.Of<Tuning>().AbsorbDuration));

    public SahrilsAegis(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.ExplosionPrimaryAttributeCoefficient;
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = tuned.TargetThreshold;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var shield = Owner.Auras.Apply(Shield, ctx.CurrentTime);
        ctx.ScheduleAt(shield.ExpiresAt, c =>
        {
            if (Owner.Auras.HasAura(Shield, c.CurrentTime)) return;
            var enemies = c.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : c.ActiveEnemies;
            DealAoeDamage(c, enemies);
        }, AbilityName);
    }
}
