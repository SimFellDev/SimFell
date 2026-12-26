namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheTrickster : Glyph
{
    public const int BuffEffectId = 3181;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(GlyphName, BuffEffectId, t.Of<Tuning>().Duration));

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var aura = hero.Register(hero.Tunings.Aura(Buff).WithModifiers(
            StatModifier.Add(StatType.CritChance, ForRank(Tuned.AdditionalCritChanceByRank))));
        hero.OnCastStarted += (ability, _, now) =>
        {
            if (ability.Category == AbilityCategory.Power) hero.Auras.Apply(aura, now);
        };
    }
}
