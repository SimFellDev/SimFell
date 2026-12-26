namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class EventHorizon : ElarionAbility
{
    public const int BuffEffectId = 2312;
    public const double BuffDamage = 1.2;
    public const double HeartseekerReductionSeconds = 0.5;
    public const double StarfallReductionSeconds = 1.5;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Event Horizon", BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.More(StatType.DamageScale, t.Of<Tuning>().BuffDamage)));

    public EventHorizon(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        GlobalCooldownSeconds = AbilityCastTime;
        GlobalCooldownScalesWithHaste = true;
        owner.FocusCostMultipliers.Add(now => owner.Auras.HasAura(Buff, now) ? Tuned.ResourceCostMultiplier : 1.0);
        owner.CooldownRecoveryCompounds.Add(now => owner.Auras.HasAura(Buff, now) ? 1.0 + owner.GetHaste(now) : 1.0);
        owner.CooldownAccelerationAuraIds.Add(Buff.Id);
    }

    public override void Connect()
    {
        var hero = Elarion;
        var heartseeker = hero.GetAbility<HeartseekerBarrage>();
        var starfall = hero.GetAbility<StarfallVolley>();
        hero.GetAbility<HighwindArrow>()!.Hit += (in hit) =>
        {
            if (heartseeker != null && hit.SimContext is { } ctx && hero.Auras.HasAura(Buff, ctx.CurrentTime))
                hero.ReduceCooldown(heartseeker, SimTime.FromSeconds(Tuned.HeartseekerReductionSeconds), ctx.CurrentTime);
        };
        if (heartseeker == null || starfall == null) return;
        heartseeker.ArrowLanded += ctx =>
        {
            if (hero.Auras.HasAura(Buff, ctx.CurrentTime))
                hero.ReduceCooldown(starfall, SimTime.FromSeconds(Tuned.StarfallReductionSeconds), ctx.CurrentTime);
        };
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Owner;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        hero.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
