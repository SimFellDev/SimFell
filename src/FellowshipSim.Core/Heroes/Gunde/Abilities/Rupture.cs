namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class Rupture : GundeAbility
{
    public const int OpenWoundsEffectId = 3233;
    public const double OpenWoundsSeconds = 18.0;
    public const double OpenWoundsSlaughterDamage = 1.2;

    public static readonly AuraDef OpenWounds = AuraDef.Effect("Open Wounds", OpenWoundsEffectId, OpenWoundsSeconds);

    public Rupture(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown);
        RendShare = Constants.PerTargetAccumulatedBleedDamageToDotScaler;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        RendingPulse(ctx, BeginRend(ctx), Single(target));
        if (target is { IsSleeping: false }) target.Auras.Apply(OpenWounds, ctx.CurrentTime);
    }
}
