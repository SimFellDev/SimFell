namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class Siegebreaker : HelenaAbility
{
    public const int BuffEffectId = 2192;
    public const double AbilityDamage = 1.25;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomingDamageMultiplier)));

    public Siegebreaker(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        IgnoresGcd = true;
        owner.AbilityDamageMultipliers.Add((ability, now) =>
            ability is ShieldSlam or ShieldThrow or Shockwave && owner.Auras.HasAura(Buff, now) ? Tuned.AbilityDamage : 1.0);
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
        var hero = Helena;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        hero.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
