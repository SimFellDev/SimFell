namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheSubduer : Glyph
{
    public const double LowHealthThreshold = 0.30;

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var multiplier = ForRank(Tuned.DamageBonusAgainstLowHealthEnemiesByRank);
        hero.TargetDamageMultipliers.Add((target, _) => target.HealthFraction <= Tuned.LowHealthThreshold ? multiplier : 1.0);
    }
}
