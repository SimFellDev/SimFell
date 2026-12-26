namespace FellowshipSim.Core.Customization.RelicPassives;

public partial class AccursedTrophy : RelicPassive
{
    public const int EffectId = 3269;

    public const double DurationSeconds = 20.0;

    public const double PrimaryStatBonus = 1.2;
    public const int MaxStacks = 50;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Drakheim's Absolution", EffectId,
        t.Of<Tuning>().DurationSeconds, t.Of<Tuning>().MaxStacks,
        modifiers: StatModifier.More(StatType.PrimaryAttribute, t.Of<Tuning>().PrimaryStatBonus)));

    public override int Id => RelicPassiveId;
    public override string Name => RelicPassiveName;
    public override IReadOnlyList<RelicItem> Items => RelicPassiveItems;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability.Category == AbilityCategory.Spirit) hero.Auras.Apply(Buff, now);
        };
    }
}
