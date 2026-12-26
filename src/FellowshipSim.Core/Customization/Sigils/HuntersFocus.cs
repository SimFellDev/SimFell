namespace FellowshipSim.Core.Customization.Sigils;

public partial class HuntersFocus : Sigil
{
    public const int BuffEffectId = 2141;

    public const double DurationSeconds = 8.0;

    public const int MaxStacks = 5;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Trait : Focused Haste", BuffEffectId,
        t.Of<Tuning>().DurationSeconds, t.Of<Tuning>().MaxStacks));

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var aura = hero.Register(hero.Tunings.Aura(Buff).WithModifiers(StatModifier.Add(StatType.HasteRating, ForRank(Tuned.AdditionalHasteRatingByRank))));
        EnemyTarget? focus = null;
        hero.OnCastCompleted += (ability, target, now) =>
        {
            if (ability.HealedAlly != null) return;
            var enemy = ability.StruckEnemy ?? target;
            if (enemy == null || !ability.TargetedOffensive) return;
            if (focus != null && focus != enemy) hero.Auras.Remove(aura, now);
            focus = enemy;
            hero.Auras.Apply(aura, now);
        };
    }
}
