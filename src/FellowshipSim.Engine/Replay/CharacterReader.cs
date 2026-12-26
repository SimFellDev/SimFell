using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.StatEnchants;
using System.Text.Json.Nodes;
using FellowshipSim.Core;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

public static class CharacterReader
{
    public const int MaxAugmentationRank = 4;

    private const int LegendaryQuality = 6;


    public static CharacterBuild FromCombatantInfo(JsonObject combatant, string playerName, string hero)
    {
        var gear = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in combatant[CombatantInfoFields.Gear]?.AsArray() ?? [])
        {
            foreach (var attribute in item?[CombatantInfoFields.Attributes]?.AsArray() ?? [])
            {
                if (Str(attribute?[FellowshipLogsFields.Name]) is { } name) gear[name] = gear.GetValueOrDefault(name) + Num(attribute?[CombatantInfoFields.Value]);
            }
        }

        var build = new CharacterBuild
        {
            Name = playerName,
            Hero = hero,
            PrimaryStat = Enum.GetValues<MainStat>().Max(stat => gear.GetValueOrDefault(AttributeNames.Of(stat))),
            Stamina = gear.GetValueOrDefault(AttributeNames.Stamina),
            MaxHealth = Num(combatant[CombatantInfoFields.Health]),
            Armor = Num(combatant[CombatantInfoFields.Armor]),
            CritRating = gear.GetValueOrDefault(AttributeNames.CriticalStrike),
            HasteRating = gear.GetValueOrDefault(AttributeNames.Haste),
            ExpertiseRating = gear.GetValueOrDefault(AttributeNames.Expertise),
            SpiritRating = gear.GetValueOrDefault(AttributeNames.Spirit),
        };

        foreach (var talent in combatant[CombatantInfoFields.Talents]?.AsArray() ?? [])
        {
            var id = (int)Num(talent?[FellowshipLogsFields.Id]) - LogIds.TalentOffset;
            if (id > 0) build.Talents.Add(id);
        }

        var augmentations = new List<RankedEntry>();
        var glyphs = new List<RankedEntry>();
        var statEnchants = new List<RankedEntry>();
        var statEnchantCounts = new Dictionary<int, int>();
        foreach (var item in combatant[CombatantInfoFields.Gear]?.AsArray() ?? [])
        {
            if (item == null) continue;
            var itemId = (int)Num(item[FellowshipLogsFields.Id]);
            var itemLevel = (int)Num(item[CombatantInfoFields.ItemLevel]);
            var enchantRating = itemLevel > 0 ? GearLevels.StatEnchantRating(itemLevel) : StatEnchant.RatingPerEnchant;
            if (Catalog.RelicItemOf(itemId) != null)
            {
                if (build.Relic1ItemId == 0) build.Relic1ItemId = itemId;
                else build.Relic2ItemId = itemId;
            }
            foreach (var trait in item[CombatantInfoFields.Traits]?.AsArray() ?? [])
            {
                var id = (int)Num(trait?[FellowshipLogsFields.Id]) - LogIds.AugmentationOffset;
                var rank = (int)Num(trait?[CombatantInfoFields.Rank], 1);
                if (StatEnchant.Find(id) != null)
                {
                    AddRank(statEnchants, id, rank, Str(trait?[FellowshipLogsFields.Name]));
                    statEnchantCounts[id] = statEnchantCounts.GetValueOrDefault(id) + BuildModifiers.StatEnchantsFor(rank, enchantRating);
                }
                else AddRank(augmentations, id, rank, Str(trait?[FellowshipLogsFields.Name]));
            }
            foreach (var blessing in item[CombatantInfoFields.Blessings]?.AsArray() ?? [])
            {
                var name = Str(blessing?[FellowshipLogsFields.Name]) ?? "";
                var at = glyphs.FindIndex(x => x.Name == name);
                if (at < 0) glyphs.Add(new RankedEntry(Catalog.GlyphIdByName(name), (int)Num(blessing?[CombatantInfoFields.Level], 1), name));
                else glyphs[at] = new RankedEntry(glyphs[at].Id, glyphs[at].Rank + (int)Num(blessing?[CombatantInfoFields.Level], 1), name);
            }
            if (GemItem.Find((int)Num(item[CombatantInfoFields.Gem]?[FellowshipLogsFields.Id])) is { } gem) build.SocketedGemIds.Add(gem.Id);
            foreach (var bonus in item[CombatantInfoFields.GemPowers]?.AsArray() ?? [])
            {
                if (Enum.TryParse(Str(bonus?[FellowshipLogsFields.Name]), out GemColor color)) build.GearGemBonuses[color] = build.GearGemBonuses.GetValueOrDefault(color) + 1;
            }
            if (Num(item[CombatantInfoFields.Quality]) >= LegendaryQuality) build.LegendaryItemIds.Add(itemId);
            if (GearItem.Find(hero, itemId) is { } worn
                && GearSlots.Of(worn.Kind).Where(s => build.Gear.All(g => g.Slot != s)).ToList() is [var slot, ..])
            {
                AddPiece(build, worn, slot, item, itemLevel);
            }
        }

        var weaponRating = build.Gear.FirstOrDefault(p => p.Slot == GearSlot.Weapon) is { } armed ? GearLevels.StatEnchantRating(armed.ItemLevel) : StatEnchant.RatingPerEnchant;
        foreach (var trait in (combatant[CombatantInfoFields.WeaponTraits]?.AsArray() ?? []).Concat(combatant[CombatantInfoFields.NeckTraits]?.AsArray() ?? []))
        {
            var id = (int)Num(trait?[FellowshipLogsFields.Id]);
            var points = (int)Num(trait?[CombatantInfoFields.Points]);
            if (points <= 0) continue;
            if (id >= LogIds.AugmentationOffset && StatEnchant.Find(id - LogIds.AugmentationOffset) != null)
            {
                AddRank(statEnchants, id - LogIds.AugmentationOffset, points * weaponRating, null);
                statEnchantCounts[id - LogIds.AugmentationOffset] = statEnchantCounts.GetValueOrDefault(id - LogIds.AugmentationOffset) + points;
            }
            else if (id >= LogIds.AugmentationOffset) AddRank(augmentations, id - LogIds.AugmentationOffset, points, null, cap: true);
            else if (build.WeaponAbilityId == 0) build.WeaponAbilityId = id;
        }

        if (build.WeaponAbilityId == 0 && build.Gear.FirstOrDefault(p => p.Slot == GearSlot.Weapon) is { } weapon)
        {
            build.WeaponAbilityId = GearItem.Find(hero, weapon.ItemId)?.WeaponAbilityId ?? 0;
        }

        build.Augmentations.AddRange(augmentations.Select(t => new BuildEntry(t.Id, Math.Min(MaxAugmentationRank, t.Rank), t.Name)));
        build.Glyphs.AddRange(glyphs.Select(b => new BuildEntry(b.Id, b.Rank, b.Name)));
        build.StatEnchants.AddRange(statEnchants.Select(e => new BuildEntry(e.Id, e.Rank, e.Name)));
        foreach (var (id, count) in statEnchantCounts) build.StatEnchantCounts[id] = count;
        foreach (var (color, power) in GemItem.PowerByColor(build.SocketedGemIds, build.GearGemBonuses, 1.0)) build.GemPower[color] = power;
        return build;
    }

    private static void AddPiece(CharacterBuild build, GearItem worn, GearSlot slot, JsonNode item, int itemLevel)
    {
        var tempers = (int)Num(item[CombatantInfoFields.Upgrades]);
        var quality = item[CombatantInfoFields.Quality] is null ? null : (int?)Num(item[CombatantInfoFields.Quality]);
        var rarity = quality is { } logged ? GearLevels.RarityOfQuality(logged) : worn.Rarity;
        if (rarity is { } known && worn.Drops(itemLevel > 0 ? itemLevel : worn.ItemLevel, known))
        {
            build.Gear.Add(new GearPiece(slot, worn.Id, Math.Clamp(tempers, 0, GearLevels.HighestMaxTempers(known)), itemLevel, known));
            return;
        }
        build.UnreadItems.Add(new UnreadItem(worn.Id, worn.Name, itemLevel, quality ?? 0, tempers));
    }

    private static void AddRank(List<RankedEntry> list, int id, int rank, string? name, bool cap = false)
    {
        if (id <= 0) return;
        var at = list.FindIndex(e => e.Id == id);
        if (at < 0)
        {
            list.Add(new RankedEntry(id, cap ? Math.Min(MaxAugmentationRank, rank) : rank, name));
            return;
        }
        var total = list[at].Rank + rank;
        list[at] = new RankedEntry(id, cap ? Math.Min(MaxAugmentationRank, total) : total, list[at].Name ?? name);
    }

    private static string? Str(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static double Num(JsonNode? node, double fallback = 0)
    {
        if (node is not JsonValue value) return fallback;
        if (value.TryGetValue<double>(out var number)) return number;
        if (value.TryGetValue<long>(out var whole)) return whole;
        return fallback;
    }

    private readonly record struct RankedEntry(int Id, int Rank, string? Name);
}
