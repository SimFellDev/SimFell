namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheTrickster : Glyph
{
    public const int BuffEffectId = 3181;

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var aura = hero.Register(AuraDef.Effect(GlyphName, BuffEffectId, Constants.Duration,
            modifiers: StatModifier.Add(StatType.CritChance, ForRank(Constants.AdditionalCritChanceByRank))));
        hero.OnCastStarted += (ability, _, now) =>
        {
            if (ability.Category == AbilityCategory.Power) hero.Auras.Apply(aura, now);
        };
    }
}
