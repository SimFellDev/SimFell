namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheMystic : Glyph
{
    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var perStep = ForRank(Tuned.PowerValuesPerSpiritAmountInPercentageByRank) / Percentage.PerFraction;
        double Power(Ability ability, SimTime now) =>
            ability.Category == AbilityCategory.Power
                ? 1.0 + perStep * (Math.Min(hero.SpiritPercent(now), Tuned.SpiritThreshold) * Percentage.PerFraction / Tuned.SpiritAmountPerPowerInPercentage)
                : 1.0;
        hero.AbilityDamageMultipliers.Add(Power);
        hero.AbilityHealMultipliers.Add(Power);
    }
}
