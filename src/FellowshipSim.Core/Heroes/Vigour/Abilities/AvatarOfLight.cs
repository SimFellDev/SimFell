namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class AvatarOfLight : VigourAbility
{
    public const int BuffEffectId = 1333;
    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().SelfBuffDuration));

    public AvatarOfLight(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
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
        var hero = Vigour;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        HealArea(ctx, Tuned.HealIntellectCoefficient, ctx.Party.Count);
        Enlighten(ctx, Tuned.SelfBuffDuration);
    }

    public void Enlighten(SimulationContext ctx, double seconds)
    {
        if (seconds > 0) Vigour.Auras.Apply(Tunings.Aura(Buff).WithDuration(seconds), ctx.CurrentTime);
    }
}
