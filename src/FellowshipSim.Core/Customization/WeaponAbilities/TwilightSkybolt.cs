namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class TwilightSkybolt : Ability
{
    public const int EclipseEffectId = 70;

    public const int CastsPerEclipseCycle = 3;

    public static readonly AuraDef Eclipse = AuraDef.Effect("Twilight Skybolt: Eclipse", EclipseEffectId,
        maxStacks: Constants.PowerChargeMaxCharges);

    public TwilightSkybolt(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamagePrimaryAttributeCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges);
        ChargesRechargeWithHaste = true;
        IgnoresGcd = true;
        HealsAnAlly = true;
    }

    public double EclipseMultiplier(SimTime now) => 1.0 + Constants.PowerChargeBonusPerStack * Owner.Auras.GetStacks(Eclipse, now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        double power = EclipseMultiplier(now);
        StruckEnemy = null;
        HealedAlly = null;
        if (Owner.CastMember == null && target is { IsSleeping: false }) DealDamage(ctx, StruckEnemy = EnemyStruck(ctx, target), power);
        else if (HealedMember(ctx) is { } member) Heal(ctx, HealedAlly = member, Constants.HealPrimaryAttributeCoefficient * power);
        if (Owner.Auras.GetStacks(Eclipse, now) >= CastsPerEclipseCycle - 1) Owner.Auras.Remove(Eclipse, now);
        else Owner.Auras.Apply(Eclipse, now);
    }

    private EnemyTarget EnemyStruck(SimulationContext ctx, EnemyTarget target) =>
        ctx.Outcomes.ChooseTarget(Id, ctx.ActiveEnemies, ctx, preferred: target) is { IsSleeping: false } struck ? struck : target;

    private PartyMember? HealedMember(SimulationContext ctx)
    {
        if (Owner.FollowsLog && ctx.Outcomes.SelectMembers(Id, ctx.Party, 1, ctx) is [var logged, ..]) return logged;
        return Owner.CastMember ?? PartyTargets.LeastHealth(ctx);
    }
}
