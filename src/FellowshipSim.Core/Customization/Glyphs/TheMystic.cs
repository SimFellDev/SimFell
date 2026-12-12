namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheMystic : Glyph
{
    public static readonly double[] PowerPerStepByRank = [0.003, 0.005, 0.008, 0.012];

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var perStep = ForRank(PowerPerStepByRank);
        double Power(Ability ability, SimTime now) =>
            ability.Category == AbilityCategory.Power
                ? 1.0 + perStep * (Math.Min(hero.SpiritPercent(now), Constants.SpiritThreshold) * Percentage.PerFraction / Constants.SpiritAmountPerPowerInPercentage)
                : 1.0;
        hero.AbilityDamageMultipliers.Add(Power);
        hero.AbilityHealMultipliers.Add(Power);
    }
}
