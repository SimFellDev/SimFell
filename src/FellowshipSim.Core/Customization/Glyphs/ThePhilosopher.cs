namespace FellowshipSim.Core.Customization.Glyphs;

public partial class ThePhilosopher : Glyph
{
    public const int BuffEffectId = 3189;
    public const double RefreshCarryoverFraction = 0.3;

    public static readonly AuraDef Buff = AuraDef.Effect(GlyphName, BuffEffectId, Constants.Duration)
        with { RefreshCarryoverFraction = RefreshCarryoverFraction };

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var spiritPerStep = ForRank(Constants.CurrentSpiritPerIncreaseByRank);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability.Category != AbilityCategory.Major) return;
            var spiritPercent = Math.Min(hero.SpiritPercent(now), Constants.SpiritThreshold) * Percentage.PerFraction;
            var bonus = Constants.IncreasePerSpirit * spiritPercent / spiritPerStep;
            hero.Auras.Apply(Buff.WithModifiers(
                StatModifier.Add(StatType.Haste, bonus),
                StatModifier.Add(StatType.Expertise, bonus),
                StatModifier.Add(StatType.CritChance, bonus)), now);
        };
    }
}
