namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class TwinSoulsArmyOfOne : MeikoAbility
{
    public const int BuffEffectId = 1547;
    public const double BuffSeconds = 20.0;
    public const double BuffDamage = 1.2;

    public const double DamageTaken = 0.6;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Twin Souls: Army of One", BuffEffectId, t.Of<Tuning>().BuffSeconds,
        modifiers: [StatModifier.More(StatType.DamageScale, t.Of<Tuning>().BuffDamage),
            StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().DamageTaken)]));

    public TwinSoulsArmyOfOne(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        IgnoresGcd = true;
        Sibling = new SiblingOfWind(owner);
    }

    public SiblingOfWind Sibling { get; }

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
        Sibling.Begin(ctx, target);
    }
}
