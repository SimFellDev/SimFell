namespace FellowshipSim.Core.Customization.Glyphs;

public partial class ThePhilosopher : Glyph
{
    public const int BuffEffectId = 3189;
    public const double RefreshCarryoverFraction = 0.3;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(GlyphName, BuffEffectId, t.Of<Tuning>().Duration)
        with { RefreshCarryoverFraction = t.Of<Tuning>().RefreshCarryoverFraction });

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var spiritPerStep = ForRank(Tuned.CurrentSpiritPerIncreaseByRank);
        var buff = hero.Tunings.Aura(Buff);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability.Category != AbilityCategory.Major) return;
            var spiritPercent = Math.Min(hero.SpiritPercent(now), Tuned.SpiritThreshold) * Percentage.PerFraction;
            var bonus = Tuned.IncreasePerSpirit * spiritPercent / spiritPerStep;
            hero.Auras.Apply(buff.WithModifiers(
                StatModifier.Add(StatType.Haste, bonus),
                StatModifier.Add(StatType.Expertise, bonus),
                StatModifier.Add(StatType.CritChance, bonus)), now);
        };
    }
}
