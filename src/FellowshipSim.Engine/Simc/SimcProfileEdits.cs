using System.Text.RegularExpressions;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Editing;
using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Augmentations;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Engine.Simc;

public static partial class SimcProfileEdits
{
    private const string LineSpace = " \t", AssignSymbol = "=", CopyStart = SimProfile.Copy + "=\"";

    private static readonly string[] Bools = [SimcProfile.TrueText, SimcProfile.FalseText];

    [GeneratedRegex(@"[A-Za-z0-9_]*\z")]
    private static partial Regex PartBefore();

    public static CompletionList? Open(SimcFile file, string text, int at, bool always, CompletionList? actions, IReadOnlyCollection<string>? keys = null,
        CharacterBuild? build = null)
    {
        at = Math.Min(at, text.Length);
        var lineStart = at == 0 ? 0 : text.LastIndexOf('\n', at - 1) + 1;
        var before = text[lineStart..at];
        var trimmed = before.TrimStart();
        if (trimmed.StartsWith('#') || (SimcProfile.IsActionLine(trimmed) && trimmed.Contains('='))) return actions;

        var line = text.AsSpan(0, lineStart).Count('\n');
        var assignAt = trimmed.IndexOf('=');
        var block = BlockKeys(text, lineStart);
        if (assignAt < 0 && EngineOverrideLine.IsKey(trimmed) && (keys == null || keys.Contains(SimProfile.Override)))
        {
            return OverrideList(text, at, trimmed, always, () => build != null ? [build] : BuildsAt(file, line));
        }
        if (assignAt < 0) return keys != null ? LineKeyList(file, text, at, trimmed, always, keys, block) : KeyList(file, text, at, line, trimmed, always, actions, block);
        if (!file.ProfileLines.Contains(line)) return actions;

        var key = trimmed[..assignAt].TrimEnd().TrimEnd('+');
        var value = trimmed[(assignAt + 1)..];
        var valueStart = at - value.Length;
        if (key.StartsWith(DungeonProfile.PullPrefix, StringComparison.Ordinal)) return PullList(file, text, at, valueStart, key, value, always);
        if (key == SimProfile.Party) return null;
        if (key == SimProfile.Copy) return SourceList(file, text, at, line, value, always);
        if (block != null && key is PartyMemberLine.RoleKey or PartyMemberLine.HeroKey) return MemberValueList(text, at, key, value.Trim(), always);
        if (key == SimProfile.IncomingHit) return IncomingHitList(text, at, value, always);

        var items = ValueItems(file, key, value, out var partial);
        return items == null ? null : List(items, partial, text, at, always);
    }

    private static CompletionList? List(IReadOnlyList<Completion> items, string partial, string text, int at, bool always)
    {
        var found = ListEdits.Filter(items, partial, always);
        if (found == null || found.Count == 0) return null;
        var (from, to) = CodeEdits.PartAt(text, at);
        return new CompletionList(found.Take(CodeEdits.MaxItems).ToList(), from, to);
    }

    private static HashSet<string>? BlockKeys(string text, int lineStart)
    {
        var keys = new HashSet<string>();
        var above = text[..lineStart].Split('\n');
        for (var i = above.Length - 1; i >= 0; i--)
        {
            var key = SimProfile.KeyOf(above[i].Trim());
            if (key == SimProfile.Party) return keys;
            if (key == SimProfile.Copy) return null;
            keys.Add(key);
        }
        return null;
    }

    private static List<CharacterBuild> BuildsAt(SimcFile file, int line)
    {
        IEnumerable<SimcSection> sections = line < file.HeroLine ? file.Sections : [file.SectionAt(line)];
        return [.. sections.Select(s => s.Build()).OfType<CharacterBuild>()];
    }

    private static CompletionList? OverrideList(string text, int at, string part, bool always, Func<IReadOnlyList<CharacterBuild>> builds)
    {
        var parts = part.Split(EngineOverrideLine.Separator);
        var after = text.AsSpan(CodeEdits.PartAt(text, at).To).TrimStart(LineSpace);
        var next = after.Length > 0 ? after[0] : ' ';
        string? Then(string word, char symbol) => next == symbol ? null : $"{word}{symbol}";

        if (parts.Length == (int)OverridePart.Kind + 1)
        {
            return List([.. EngineOverrideLine.KindNames.Select(k => Item(k, AplTokenKind.Keyword, Then(k, EngineOverrideLine.Separator)))], parts[^1], text, at, always);
        }
        if (parts.Length > (int)OverridePart.Value + 1 || EngineOverrideLine.KindOf(parts[(int)OverridePart.Kind]) is not { } kind) return null;
        var names = builds().Select(b => OverrideNames.Of(b));
        var items = parts.Length == (int)OverridePart.Record + 1
            ? names.SelectMany(n => n.Records(kind)).Select(r => Item(r.Slug, AplTokenKind.Named, Then(r.Slug, EngineOverrideLine.Separator), r.Name))
            : names.SelectMany(n => n.Values(kind, parts[(int)OverridePart.Record])).Select(v => Item(v.Name, AplTokenKind.Keyword, Then(v.Name, '='), AbilityFields.Text(v.Default)));
        return List([.. items], parts[^1], text, at, always);
    }

    private static CompletionList? SourceList(SimcFile file, string text, int at, int line, string value, bool always)
    {
        var quoted = false;
        var comma = -1;
        for (var i = 0; i < value.Length && comma < 0; i++)
        {
            if (value[i] == '"') quoted = !quoted;
            else if (value[i] == ',' && !quoted) comma = i;
        }
        if (comma < 0 || file.ProfileHero == null || line <= file.HeroLine) return null;

        var entry = value[(comma + 1)..].TrimStart();
        var names = file.Sections.Where(s => s.FirstLine < line && s.Name.Length > 0).Select(s => s.Name).Distinct();
        var found = ListEdits.Filter([.. names.Select(n => Item(n, AplTokenKind.Named, CopyLine.Quoted(n)))], entry.TrimStart('"'), always);
        if (found == null || found.Count == 0) return null;
        var rest = text[at..];
        var lineEnd = rest.IndexOf('\n') is >= 0 and var newLine ? newLine : rest.Length;
        return new CompletionList(found, at - entry.Length, at + rest[..lineEnd].TrimEnd().Length);
    }

    private static List<Completion> MemberKeys(HashSet<string> block, Func<string, AplTokenKind, Completion> key) =>
        [.. PartyMemberLine.Keys.Where(k => !block.Contains(k)).Select(k => key(k, AplTokenKind.Keyword)), key(SimProfile.Party, AplTokenKind.Keyword)];

    private static CompletionList? MemberValueList(string text, int at, string key, string partial, bool always) => key == PartyMemberLine.RoleKey
        ? List(PartyMemberLine.RoleNames.Select(r => Item(r, AplTokenKind.Named)).ToList(), partial, text, at, always)
        : List(GameHeroData.Heroes.Select(h => Item(h.Name, AplTokenKind.Named, null, h.Role.ToString())).ToList(), partial, text, at, always);

    private static CompletionList? KeyList(SimcFile file, string text, int at, int line, string part, bool always, CompletionList? actions, HashSet<string>? block)
    {
        if (part.StartsWith(DungeonProfile.PullPrefix, StringComparison.Ordinal))
        {
            return List(PullNames(file).Select(p => Item(p, AplTokenKind.List, $"{p}+=/")).ToList(), part[DungeonProfile.PullPrefix.Length..], text, at, always);
        }
        if (part.Contains('.')) return actions;

        var section = file.SectionAt(line);
        var isCopy = section.FirstLine > 0;
        var used = file.Profile.Split('\n')[section.FirstLine..section.EndLine].Select(l => SimProfile.KeyOf(l.Trim())).ToHashSet();
        var endsAtEquals = text.AsSpan(at).TrimStart(LineSpace).StartsWith(AssignSymbol) || text.AsSpan(at).TrimStart(LineSpace).StartsWith(AplParser.AppendSymbol);
        Completion Key(string key, AplTokenKind kind) => Item(key, kind, endsAtEquals ? null : $"{key}=");

        var items = new List<Completion>();
        if (block != null) items.AddRange(MemberKeys(block, Key));
        else if (file.ProfileHero == null) items.AddRange(BuildHeroes.Names.Select(h => Item(AplNames.Slug(h), AplTokenKind.List, endsAtEquals ? null : $"{AplNames.Slug(h)}=\"", h)));
        else items.AddRange(SimcProfile.Keys.Where(k => k == SimcProfile.BagKey || !used.Contains(k)).Select(k => Key(k, AplTokenKind.Keyword)));
        if (!isCopy)
        {
            items.AddRange(SimProfile.SettingNames.Where(k => !used.Contains(k)).Select(k => Key(k, AplTokenKind.Keyword)));
            items.AddRange(DungeonProfile.Keys.Where(k => !used.Contains(k)).Select(k => Key(k, AplTokenKind.Keyword)));
            items.Add(Item(DungeonProfile.PullPrefix[..^1], AplTokenKind.List, DungeonProfile.PullPrefix));
            if (block == null) items.Add(Key(SimProfile.Party, AplTokenKind.Keyword));
            items.Add(Key(SimProfile.IncomingHit, AplTokenKind.Keyword));
        }

        List<Completion> starts = [OverrideKey(text, at)];
        if (file.ProfileHero != null && line > file.HeroLine) starts.Add(Item(SimProfile.Copy, AplTokenKind.Keyword, endsAtEquals ? null : CopyStart));
        IReadOnlyList<Completion> keys = [.. List(items, part, text, at, always)?.Items ?? [], .. List(starts, part, text, at, always)?.Items ?? []];
        var actionItems = actions?.Items.Where(i => file.ProfileHero == null || i.Text == AplActionLine.ListPrefix).ToList() ?? [];
        var (from, to) = CodeEdits.PartAt(text, at);
        return actionItems.Count + keys.Count == 0 ? null : new CompletionList([.. actionItems, .. keys.Where(i => actionItems.All(a => a.Text != i.Text))], from, to);
    }

    private static Completion OverrideKey(string text, int at) =>
        Item(SimProfile.Override, AplTokenKind.Keyword, text.AsSpan(at).StartsWith([EngineOverrideLine.Separator]) ? null : EngineOverrideLine.Prefix);

    private static CompletionList? LineKeyList(SimcFile file, string text, int at, string part, bool always, IReadOnlyCollection<string> keys,
        HashSet<string>? block)
    {
        var used = file.Profile.Split('\n').Select(l => SimProfile.KeyOf(l.Trim())).ToHashSet();
        var endsAtEquals = text.AsSpan(at).TrimStart(LineSpace).StartsWith(AssignSymbol);
        Completion Key(string key, AplTokenKind kind) => Item(key, kind, endsAtEquals ? null : $"{key}=");
        if (keys.Contains(SimProfile.Party))
        {
            return List(block != null ? MemberKeys(block, Key) : [Key(SimProfile.Party, AplTokenKind.Keyword)], part, text, at, always);
        }
        var items = keys.Where(k => k is SimProfile.IncomingHit || !used.Contains(k)).Select(k => k == SimProfile.Override ? OverrideKey(text, at) : Key(k, AplTokenKind.Keyword)).ToList();
        return List(items, part, text, at, always);
    }

    private static IReadOnlyList<Completion>? ValueItems(SimcFile file, string key, string value, out string partial)
    {
        partial = PartBefore().Match(value).Value;
        if (SimProfile.BoolSettingNames.Contains(key) || key == SimcProfile.StatsFromOldProfileKey) return Words(Bools);
        if (key == SimProfile.Composition) return Words([PartyCompositionLine.Default]);
        if (key == SimProfile.DropTempers) return Words([SimProfile.MostDropTempers]);
        if (key == SimProfile.Dungeon) return Words([.. DefaultDungeons.Names, .. GameDungeon.All.Where(d => d.Name.Length > 0 && d.Placements.Count > 0).Select(d => d.Name)]);
        if (key == DungeonProfile.AffixesKey)
        {
            var entry = partial;
            var listed = value.Split(',').Select(a => a.Trim()).ToHashSet();
            return Words([.. DungeonAffix.All.Select(a => a.Key).Where(k => k == entry || !listed.Contains(k))]);
        }

        if (NamesOf(key, file.ProfileHero) is { } named)
        {
            var slash = value.LastIndexOf('/');
            var entry = value[(slash + 1)..];
            if (entry.Contains(':')) return null;
            var listed = value.Split('/').Select(e => e.Split(':')[0].Trim()).ToHashSet();
            return named.Where(n => n.Text == entry || !listed.Contains(n.Text)).ToList();
        }

        if (GearLineItems(key, file.ProfileHero) is not { } gear) return null;
        return value.Contains(',') ? value[(value.LastIndexOf(',') + 1)..].Contains('=') ? null : [Option(SimcProfile.IdOption), Option(SimcProfile.TempersOption)] : gear;
    }

    private static Completion Option(string key) => Item(key, AplTokenKind.Keyword, $"{key}=");

    private static List<Completion> Words(IEnumerable<string> words) => words.Select(w => Item(w, AplTokenKind.Keyword)).ToList();

    private static List<Completion>? NamesOf(string key, string? hero)
    {
        List<Completion> Ranked(IEnumerable<string> names) => names.Distinct().Select(n => Item(n, AplTokenKind.Named, $"{n}:")).ToList();
        IEnumerable<string> Slugs(IEnumerable<Augmentation> all) => all.Select(a => AplNames.Slug(a.Name));
        var colours = Enum.GetValues<GemColor>().Select(c => AplNames.Slug(c.ToString()));

        switch (key)
        {
            case SimcProfile.TalentsKey when hero != null:
                var tree = BuildHeroes.Create(hero).TalentTreeSlots.Select(s => BuildHeroes.TalentName(hero, s.TalentId)).OfType<string>();
                return tree.Select(n => Item(AplNames.Slug(n), AplTokenKind.Named, null, n)).DistinctBy(i => i.Text).ToList();
            case SimcProfile.TalentsKey:
                return null;
            case SimcProfile.AspectsKey: return Ranked(Slugs(Catalog.AllAugmentations.OfType<Aspect>()));
            case SimcProfile.SigilsKey: return Ranked(Slugs(Catalog.AllAugmentations.OfType<Sigil>()));
            case SimcProfile.ProtectiveEnchantKey: return Ranked(Slugs(Catalog.AllAugmentations.OfType<ProtectiveEnchant>()));
            case SimcProfile.GlyphsKey: return Ranked(Catalog.AllGlyphs.Select(g => AplNames.Slug(g.Name)));
            case SimcProfile.GemsKey or SimcProfile.GearGemBonusesKey: return Ranked(colours);
            case SimcProfile.GemSocketsKey: return GemItem.All.Select(g => Item(AplNames.Slug(g.Name), AplTokenKind.Named, null, g.Name)).ToList();
            case SimcProfile.StatEnchantsKey or SimcProfile.StatEnchantCountsKey: return Ranked(StatEnchant.All.Select(e => e.Key));
            default: return null;
        }
    }

    private static List<Completion>? GearLineItems(string key, string? hero)
    {
        if (GearSlots.All.FirstOrDefault(s => GearSlots.Key(s) == key) is GearSlot.Relic1 or GearSlot.Relic2)
        {
            return Catalog.AllRelicItems.Select(r => Item(AplNames.Slug(r.Name), AplTokenKind.Named, $"{AplNames.Slug(r.Name)},{SimcProfile.IdOption}={r.Id}", r.Name)).ToList();
        }
        if (hero == null) return key is SimcProfile.LegendaryKey or SimcProfile.BagKey || GearSlots.All.Any(s => GearSlots.Key(s) == key) ? [] : null;
        if (key == SimcProfile.LegendaryKey)
        {
            return (GameHeroData.Legendaries.GetValueOrDefault(hero) ?? new Dictionary<int, string>())
                .Select(l => Item(AplNames.Slug(BuildHeroes.LegendaryName(hero, l.Key) ?? l.Value), AplTokenKind.Named, $"{AplNames.Slug(BuildHeroes.LegendaryName(hero, l.Key) ?? l.Value)},{SimcProfile.IdOption}={l.Key}", l.Value))
                .ToList();
        }
        if (key == SimcProfile.BagKey) return GearItem.Of(hero).Select(i => TemperedItem(AplNames.Slug(i.Name), i)).ToList();
        if (!GearSlots.All.Any(s => GearSlots.Key(s) == key)) return null;

        var slot = GearSlots.All.First(s => GearSlots.Key(s) == key);
        return GearItem.Of(hero).Where(i => i.Kind == GearSlots.Kind(slot))
            .Select(i => TemperedItem(slot == GearSlot.Weapon ? WeaponName(i) : AplNames.Slug(i.Name), i)).ToList();
    }

    private static Completion TemperedItem(string name, GearItem item) =>
        Item(name, AplTokenKind.Named, $"{name},{SimcProfile.IdOption}={item.Id},{SimcProfile.TempersOption}=0", $"{item.Name}, item level {item.ItemLevel}");

    private static string WeaponName(GearItem item) =>
        AplNames.Slug(Catalog.CreateWeapon(item.WeaponAbilityId)?.Name ?? GameHeroData.WeaponAbilityNames.GetValueOrDefault(item.WeaponAbilityId) ?? item.Name);

    private static CompletionList? PullList(SimcFile file, string text, int at, int valueStart, string key, string value, bool always)
    {
        var start = value.StartsWith('/') ? 1 : 0;
        var quoted = false;
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '"') quoted = !quoted;
            else if (value[i] == ',' && !quoted) start = i + 1;
        }
        var option = value[start..];
        var options = value.TrimStart('/').Split(',');
        var boss = options[0].TrimStart().StartsWith(DungeonProfile.BossPrefix, StringComparison.Ordinal);
        var assignAt = option.IndexOf('=');

        if (assignAt < 0)
        {
            var used = options.Select(o => o.Split('=')[0].Trim()).ToHashSet();
            var keys = DungeonProfile.GroupKeys.Where(k => !(boss && k == DungeonProfile.CountKey)).Concat(DungeonProfile.PullKeys)
                .Where(k => k == option.Trim() || !used.Contains(k)).Select(Option).ToList();
            if (start <= 1) keys.Add(Item($"{DungeonProfile.BossPrefix}1", AplTokenKind.Keyword));
            return List(keys, option.Trim(), text, at, always);
        }

        var name = option[..assignAt].Trim();
        var partial = option[(assignAt + 1)..];
        if (name is DungeonProfile.ChainWithKey or DungeonProfile.PullWithKey)
        {
            var self = key[DungeonProfile.PullPrefix.Length..];
            return List(PullNames(file).Where(p => p != self).Select(p => Item(p, AplTokenKind.List)).ToList(), partial, text, at, always);
        }
        return name == DungeonProfile.NameKey ? Creatures(partial, at, valueStart + start + assignAt + 1, always) : null;
    }

    private static CompletionList? IncomingHitList(string text, int at, string value, bool always)
    {
        var start = value.LastIndexOf(',') + 1;
        var option = value[start..];
        if (start == 0) return List([Item(IncomingHitLine.None, AplTokenKind.Named)], option.Trim(), text, at, always);

        var assignAt = option.IndexOf('=');
        if (assignAt < 0)
        {
            var used = value.Split(',').Skip(1).Select(o => o.Split('=')[0].Trim()).ToHashSet();
            return List(IncomingHitLine.Keys.Where(k => k == option.Trim() || !used.Contains(k)).Select(Option).ToList(), option.Trim(), text, at, always);
        }

        var partial = option[(assignAt + 1)..].Trim();
        var words = option[..assignAt].Trim() switch
        {
            IncomingHitLine.TargetKey => IncomingHitLine.TargetNames,
            IncomingHitLine.SchoolKey => IncomingHitLine.SchoolNames,
            IncomingHitLine.PresetKey => IncomingHitLine.PresetNames,
            IncomingHitLine.PhaseKey => IncomingHitLine.PhaseNames,
            _ => null,
        };
        return words == null ? null : List(words.Select(w => Item(w, AplTokenKind.Named)).ToList(), partial, text, at, always);
    }

    private static CompletionList? Creatures(string partial, int at, int from, bool always)
    {
        var name = partial.TrimStart('"');
        if (name.Length == 0 && !always) return null;
        var found = GameCreatures.All.Select(c => c.Name).Where(n => n.Length > 0).Distinct()
            .Where(n => n.Contains(name, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.StartsWith(name, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal)
            .Take(CodeEdits.MaxItems)
            .Select(n => Item(n, AplTokenKind.Named, CopyLine.Quoted(n)))
            .ToList();
        return found.Count == 0 ? null : new CompletionList(found, from, at);
    }

    private static List<string> PullNames(SimcFile file) => file.Profile.Split('\n').Select(l => SimProfile.KeyOf(l.Trim()))
        .Where(k => k.StartsWith(DungeonProfile.PullPrefix, StringComparison.Ordinal) && k.Length > DungeonProfile.PullPrefix.Length)
        .Select(k => k[DungeonProfile.PullPrefix.Length..]).Distinct().ToList();

    private static Completion Item(string text, AplTokenKind kind, string? insert = null, string? detail = null)
    {
        var shown = detail is { } given && given != text ? given : "";
        return new Completion(text, new CompletionNode(kind) { Leaf = true, Detail = shown }, insert);
    }
}
