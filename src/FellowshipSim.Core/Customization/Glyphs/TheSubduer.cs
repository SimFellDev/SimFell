namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheSubduer : Glyph
{
    public const double LowHealthThreshold = 0.30;
    public static readonly double[] DamageByRank = [0.05, 0.10, 0.15, 0.20];

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        double multiplier = 1.0 + ForRank(DamageByRank);
        hero.TargetDamageMultipliers.Add((target, _) => target.HealthFraction <= LowHealthThreshold ? multiplier : 1.0);
    }
}
