namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 1000 (Spirit ability): "Instantly heal all allies within a large radius of you for (422% of Intellect) and enter an
/// enlightened state for 9 sec, enhancing your abilities. Radiant Blast deals 50% increased damage and has no Cooldown. Heal
/// costs 50% less Mana and is Instant Cast. Circle of Light costs 50% less Mana and has no Cooldown. SPIRIT ABILITY: When you
/// activate your Spirit ability you gain Spirit of Heroism, granting +30% Haste and +600% Mana Recovery for 20 sec." Cast
/// 1.5 s (hasted), 100 Spirit Points. Combat logs: each of the 92 casts of the 24 Vigour slices heals the 4 members.
/// </summary>
public partial class AvatarOfLight : VigourAbility
{
    /// <summary>Effect 1333 "Avatar of Light": 9 seconds (tuning <c>SelfBuffDuration</c>).</summary>
    public const int BuffEffectId = 1333;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.SelfBuffDuration);

    public AvatarOfLight(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    /// <summary>Vigour's Spirit ability: it needs the Spirit ability's cost in Spirit Points.</summary>
    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        double points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            reason = explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Vigour;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        HealArea(ctx, Constants.HealIntellectCoefficient, ctx.Party.Count);
        Enlighten(ctx, Constants.SelfBuffDuration);
    }

    /// <summary>The enlightened state for <paramref name="seconds"/> (Ascending Avatar's 5 from Levitate).</summary>
    public void Enlighten(SimulationContext ctx, double seconds) => Vigour.Auras.Apply(Buff.WithDuration(seconds), ctx.CurrentTime);
}
