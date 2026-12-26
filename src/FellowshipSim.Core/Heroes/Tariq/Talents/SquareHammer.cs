using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class SquareHammer : Talent
{
    public const int StackEffectId = 3158;
    public const double StackSeconds = 20.0;
    public const double CooldownPerStackSeconds = 1.0;
    public const int ActiveEffectId = 3159;

    public static readonly AuraDef Stacks = AuraDef.Tuned(t => AuraDef.Effect("Square Hammer", StackEffectId,
        t.Of<Tuning>().StackSeconds, t.Of<Tuning>().StackingBuffConsumedByNextSpenderStackerMaxStacks));

    public static readonly AuraDef Active = AuraDef.Tuned(t => AuraDef.Effect("Square Hammer: Active", ActiveEffectId, t.Of<Tuning>().TalentDuration,
        modifiers: StatModifier.Add(StatType.Expertise, t.Of<Tuning>().AddedExpertisePerStack)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HeavyStrike>() is { } heavyStrike) heavyStrike.Struck += (ctx, _) => hero.Auras.Apply(Stacks, ctx.CurrentTime);
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is not (SkullCrusher or HammerStorm)) return;
            var stacks = hero.Auras.GetStacks(Stacks, cast.Time);
            if (stacks == 0) return;
            hero.Auras.Remove(Stacks, cast.Time);
            hero.ReduceCooldown<ThunderCall>(SimTime.FromSeconds(Tuned.CooldownPerStackSeconds * stacks), cast.Time);
            hero.Auras.Apply(Active, cast.Time);
        };
    }
}
