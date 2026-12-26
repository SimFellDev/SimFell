using FellowshipSim.Core;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

internal static class OverrideBuilds
{
    internal sealed record KindLine(CharacterBuild Build, OverrideRecordName Record, OverrideValueName Value, OverrideKind Kind)
    {
        public string Text => EngineOverrideLine.Format(new EngineOverride(Kind, Record.Slug, Value.Name, Value.Default));
    }

    public const double RankOnePower = 450, RankTwoPower = 1500;

    public static Dictionary<GemColor, double> OfEveryColour(double power) => Enum.GetValues<GemColor>().ToDictionary(color => color, _ => power);

    public static IReadOnlyList<CharacterBuild> WithEveryRecord(string hero)
    {
        int[] relics = [.. Catalog.AllRelicPassives.Select(relic => relic.Items[0].Id)];
        int[] weapons = [.. Catalog.AllWeapons.Select(weapon => weapon.WeaponAbilityId)];
        int[] legendaries = [.. Catalog.Legendaries(hero).Where(legendary => legendary.ItemIds.Count > 0).Select(legendary => legendary.ItemIds[0])];
        return
        [
            .. Enumerable.Range(0, Math.Max(relics.Length, weapons.Length)).Select(at => new CharacterBuild
            {
                Name = "x", Hero = hero, PrimaryStat = 1000, Stamina = 500,
                Talents = [.. Catalog.CreateHero(hero).TalentTreeSlots.Select(slot => slot.TalentId)],
                Augmentations = [.. Catalog.AllAugmentations.Select(augmentation => new BuildEntry(augmentation.Id, 2, augmentation.Name))],
                Glyphs = [.. Catalog.AllGlyphs.Select(glyph => new BuildEntry(glyph.Id, 2, glyph.Name))],
                LegendaryItemIds = [legendaries[at % legendaries.Length]],
                Relic1ItemId = relics[at % relics.Length],
                WeaponAbilityId = weapons[at % weapons.Length],
                GemPower = OfEveryColour(at == 0 ? RankOnePower : RankTwoPower),
            }),
            new CharacterBuild { Name = "x", Hero = hero, PrimaryStat = 1000, Stamina = 500 },
        ];
    }

    public static KindLine? LineOf(OverrideKind kind)
    {
        foreach (var build in WithEveryRecord("Rime").Concat(Catalog.Heroes.Keys.SelectMany(WithEveryRecord)))
        {
            if (OverrideNames.Of(build).Records(kind) is [var record, ..]) return new KindLine(build, record, record.Values[0], kind);
        }
        return null;
    }
}
