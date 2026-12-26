using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheSinister : Glyph
{
    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        foreach (var ability in hero.Abilities.Where(a => a.Category == AbilityCategory.Core && a is not BurstingIce))
        {
            ability.CritChanceBonus += ForRank(Tuned.AdditionalCritChanceByRank);
            ability.CritPowerMultiplier *= ForRank(Tuned.CritPowerMultiplierByRank);
        }
    }
}
