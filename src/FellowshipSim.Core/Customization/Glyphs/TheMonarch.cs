namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheMonarch : Glyph
{
    public const double HasteBonusPerPercent = 0.001;
    public const double MaxHasteBonus = 0.05;

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var acceleration = ForRank(Tuned.CooldownAccelerationByRank);
        hero.CooldownAccelerations.Add((ability, now) =>
            ability.Category == AbilityCategory.Major
                ? acceleration + Math.Min(Tuned.MaxHasteBonus, Tuned.HasteBonusPerPercent * hero.GetHaste(now) * Percentage.PerFraction)
                : 0.0);
    }
}
