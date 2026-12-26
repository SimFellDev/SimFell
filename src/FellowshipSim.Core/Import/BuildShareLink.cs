using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Import;

public static class BuildShareLink
{
    public const int Version = 3;

    private const int GearVersion = 2, ItemLevelVersion = 3;

    public const string Marker = "build#";

    public const int RelicBase = 5921;
    public const int LegendaryBase = 5898;
    public const int WeaponBase = 1558;

    public const int GearBase = 5900;

    private const int StatOrder = 7, HealthOrder = 14, GemPowerOrder = 9, ThousandthsExtraOrder = 10;
    private const int GearItemOrder = 6, TempersOrder = 2, ItemLevelOrder = 4;
    private const int TalentFirstOrder = 7, TalentGapOrder = 2;
    private const int AugmentationFirstOrder = 3, AugmentationGapOrder = 1;
    private const int GlyphFirstOrder = 8, GlyphGapOrder = 1;
    private const int GemFirstOrder = 4, EnchantFirstOrder = 6, EnchantRatingOrder = 3, OffsetOrder = 1;

    private const int MaxListItems = 64;

    private const int HeroPart = 0, BuildPart = 1, NamePart = 2, PartCount = 3;

    private const double FractionalValueScale = 1000.0;

    private const int UnsignedBits = 64, BitsPerSymbol = 6, HighestBitOfSymbol = 5, MaxLeadingZeros = 40;

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    public static string Create(string siteAddress, CharacterBuild build)
    {
        var link = $"{siteAddress}{Marker}{build.Hero.ToLowerInvariant()}.{Code(build)}";
        var name = build.Name.Trim();
        if (name.Length == 0 || name.Equals(build.Hero, StringComparison.OrdinalIgnoreCase)) return link;
        var escaped = Uri.EscapeDataString(name);
        if (escaped.EndsWith('.')) escaped = escaped[..^1] + "%2E";
        return $"{link}.{escaped}";
    }

    public static CharacterBuild? TryRead(string text)
    {
        var at = text.IndexOf(Marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return null;
        var rest = text[(at + Marker.Length)..].Trim();
        var end = rest.IndexOfAny([' ', '\r', '\n', '\t']);
        if (end >= 0) rest = rest[..end];
        var parts = rest.Split('.', PartCount);
        if (parts.Length <= BuildPart) throw new FormatException("The share link has no build after its hero.");
        var hero = BuildHeroes.Find(parts[HeroPart])
                      ?? throw new FormatException($"The share link's hero \"{parts[HeroPart]}\" is not a hero of the game.");
        var build = FromCode(parts[BuildPart]);
        build.Hero = hero;
        build.Name = parts.Length == PartCount && parts[NamePart].Length > 0 ? Uri.UnescapeDataString(parts[NamePart]) : hero;
        return build;
    }

    public static string Code(CharacterBuild build)
    {
        var writer = new BitWriter();
        var version = build.Gear.Count == 0 ? 1 : build.Gear.All(IsTopDrop) ? GearVersion : ItemLevelVersion;
        writer.ExpGolomb(version, 0);
        var stats = Stats(build);
        var thousandths = stats.Append(build.MaxHealth).Concat(build.GemPower.Values).Any(v => v != Math.Floor(v));
        var extra = thousandths ? ThousandthsExtraOrder : 0;
        writer.Bit(thousandths);
        writer.Bit(build.StatsFromOldProfile);
        writer.Bit(build.MaxHealth > 0);
        foreach (var stat in stats) writer.ExpGolomb(Number(stat, thousandths), StatOrder + extra);
        if (build.MaxHealth > 0) writer.ExpGolomb(Number(build.MaxHealth, thousandths), HealthOrder + extra);

        WriteSorted(writer, build.Talents, id => id, TalentFirstOrder, TalentGapOrder, _ => { });
        WriteSorted(writer, build.Augmentations, e => e.Id, AugmentationFirstOrder, AugmentationGapOrder, e => writer.ExpGolomb(Rank(e.Rank), 0));
        WriteSorted(writer, build.Glyphs, e => e.Id, GlyphFirstOrder, GlyphGapOrder, e => writer.ExpGolomb(Rank(e.Rank), 0));
        WriteSorted(writer, build.GemPower.ToList(), g => (int)g.Key, 0, 0, g => writer.ExpGolomb(Number(g.Value, thousandths), GemPowerOrder + extra));
        WriteSorted(writer, build.SocketedGemIds, id => id, GemFirstOrder, 0, _ => { });
        WriteSorted(writer, build.GearGemBonuses.ToList(), g => (int)g.Key, 0, 0, g => writer.ExpGolomb(Whole(g.Value), 0));
        var enchants = build.StatEnchants.Select(e => e.Id).Union(build.StatEnchantCounts.Keys).ToList();
        WriteSorted(writer, enchants, id => id, EnchantFirstOrder, 0, id =>
        {
            writer.ExpGolomb(Whole(build.StatEnchants.FirstOrDefault(e => e.Id == id)?.Rank ?? 0), EnchantRatingOrder);
            writer.ExpGolomb(Whole(build.StatEnchantCounts.GetValueOrDefault(id)), 0);
        });

        WriteOptional(writer, build.Relic1ItemId, RelicBase);
        WriteOptional(writer, build.Relic2ItemId, RelicBase);
        writer.ExpGolomb(build.LegendaryItemIds.Count, 0);
        foreach (var id in build.LegendaryItemIds) writer.ExpGolomb(Zigzag(id - LegendaryBase), OffsetOrder);
        WriteOptional(writer, build.WeaponAbilityId, WeaponBase);
        if (version >= GearVersion)
        {
            var gear = build.Gear.OrderBy(p => p.Slot).ToList();
            writer.ExpGolomb(gear.Count, 0);
            foreach (var piece in gear)
            {
                writer.ExpGolomb((int)piece.Slot, 0);
                writer.ExpGolomb(Zigzag(Whole(piece.ItemId) - GearBase), GearItemOrder);
                writer.ExpGolomb(Whole(piece.Tempers), TempersOrder);
                if (version < ItemLevelVersion) continue;
                writer.Bit(IsTopDrop(piece));
                if (IsTopDrop(piece)) continue;
                writer.ExpGolomb(piece.ItemLevel / GameGearData.ItemLevelStep, ItemLevelOrder);
                writer.ExpGolomb((int)piece.Rarity, 0);
            }
        }
        return writer.Text();
    }

    public static CharacterBuild FromCode(string code)
    {
        var reader = new BitReader(code);
        var version = reader.ExpGolomb(0);
        if (version is < 1 or > Version) throw new FormatException($"The share link is of version {version}; this SimFell reads versions 1 to {Version}.");
        var thousandths = reader.Bit();
        var old = reader.Bit();
        var health = reader.Bit();
        var extra = thousandths ? ThousandthsExtraOrder : 0;
        double ReadNumber(int order) => thousandths ? reader.ExpGolomb(order + extra) / FractionalValueScale : reader.ExpGolomb(order);
        var build = new CharacterBuild
        {
            StatsFromOldProfile = old,
            PrimaryStat = ReadNumber(StatOrder), Stamina = ReadNumber(StatOrder), Armor = ReadNumber(StatOrder), CritRating = ReadNumber(StatOrder),
            HasteRating = ReadNumber(StatOrder), ExpertiseRating = ReadNumber(StatOrder), SpiritRating = ReadNumber(StatOrder),
        };
        if (health) build.MaxHealth = ReadNumber(HealthOrder);

        ReadSorted(reader, TalentFirstOrder, TalentGapOrder, id => build.Talents.Add(id));
        ReadSorted(reader, AugmentationFirstOrder, AugmentationGapOrder, id => build.Augmentations.Add(new BuildEntry(id, reader.Int(0) + 1)));
        ReadSorted(reader, GlyphFirstOrder, GlyphGapOrder, id => build.Glyphs.Add(new BuildEntry(id, reader.Int(0) + 1)));
        ReadSorted(reader, 0, 0, c => build.GemPower[Color(c)] = ReadNumber(GemPowerOrder));
        ReadSorted(reader, GemFirstOrder, 0, id => build.SocketedGemIds.Add(id));
        ReadSorted(reader, 0, 0, c => build.GearGemBonuses[Color(c)] = reader.Int(0));
        ReadSorted(reader, EnchantFirstOrder, 0, id =>
        {
            var rating = reader.Int(EnchantRatingOrder);
            var count = reader.Int(0);
            if (rating > 0) build.StatEnchants.Add(new BuildEntry(id, rating));
            if (count > 0) build.StatEnchantCounts[id] = count;
        });

        build.Relic1ItemId = ReadOptional(reader, RelicBase);
        build.Relic2ItemId = ReadOptional(reader, RelicBase);
        var legendaries = reader.ExpGolomb(0);
        if (legendaries > MaxListItems) throw reader.Broken();
        for (var i = 0; i < legendaries; i++) build.LegendaryItemIds.Add(Id(LegendaryBase + Unzigzag(reader.ExpGolomb(OffsetOrder)), reader));
        build.WeaponAbilityId = ReadOptional(reader, WeaponBase);
        if (version >= GearVersion)
        {
            var pieces = reader.ExpGolomb(0);
            if (pieces > GearSlots.All.Count) throw reader.Broken();
            for (var i = 0; i < pieces; i++)
            {
                var slot = reader.ExpGolomb(0);
                if (slot >= GearSlots.All.Count) throw reader.Broken();
                var piece = new GearPiece((GearSlot)slot, Id(GearBase + Unzigzag(reader.ExpGolomb(GearItemOrder)), reader), reader.Int(TempersOrder));
                build.Gear.Add(version < ItemLevelVersion || reader.Bit() ? piece : AtItemLevel(piece, reader));
            }
        }
        reader.End();
        return build;
    }

    private static bool IsTopDrop(GearPiece piece) => piece.ItemLevel == TopDrops.ItemLevelOf(piece.ItemId) && piece.Rarity == TopDrops.RarityOf(piece.ItemId);

    private static GearPiece AtItemLevel(GearPiece piece, BitReader reader)
    {
        var steps = reader.ExpGolomb(ItemLevelOrder);
        var rarity = reader.ExpGolomb(0);
        if (steps < 1 || steps * GameGearData.ItemLevelStep > GameGearData.TopLegendaryItemLevel || rarity > int.MaxValue || !Enum.IsDefined((GearRarity)rarity)) throw reader.Broken();
        return piece with { ItemLevel = (int)steps * GameGearData.ItemLevelStep, Rarity = (GearRarity)rarity };
    }

    private static double[] Stats(CharacterBuild build) =>
        [build.PrimaryStat, build.Stamina, build.Armor, build.CritRating, build.HasteRating, build.ExpertiseRating, build.SpiritRating];

    private static void WriteSorted<T>(BitWriter writer, IEnumerable<T> items, Func<T, int> id, int firstOrder, int gapOrder, Action<T> rest)
    {
        var list = items.OrderBy(id).ToList();
        writer.ExpGolomb(list.Count, 0);
        var previous = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var current = Whole(id(list[i]));
            writer.ExpGolomb(current - previous, i == 0 ? firstOrder : gapOrder);
            previous = current;
            rest(list[i]);
        }
    }

    private static void ReadSorted(BitReader reader, int firstOrder, int gapOrder, Action<int> item)
    {
        var count = reader.ExpGolomb(0);
        if (count > MaxListItems) throw reader.Broken();
        var id = 0L;
        for (var i = 0; i < count; i++)
        {
            id += reader.ExpGolomb(i == 0 ? firstOrder : gapOrder);
            item(Id(id, reader));
        }
    }

    private static void WriteOptional(BitWriter writer, int id, int baseId) => writer.ExpGolomb(id == 0 ? 0 : Zigzag(Whole(id) - baseId) + 1, OffsetOrder);

    private static int ReadOptional(BitReader reader, int baseId)
    {
        var encoded = reader.ExpGolomb(OffsetOrder);
        return encoded == 0 ? 0 : Id(baseId + Unzigzag(encoded - 1), reader);
    }

    private static int Rank(int rank) => rank >= 1 ? rank - 1 : throw Negative(rank);

    private static int Whole(int value) => value >= 0 ? value : throw Negative(value);

    private static long Number(double value, bool thousandths) =>
        value >= 0 && !double.IsNaN(value) ? (long)Math.Round(thousandths ? value * FractionalValueScale : value) : throw Negative(value);

    private static ArgumentOutOfRangeException Negative(object value) => new(nameof(value), value, "A share link holds no negative values or ranks below 1.");

    private static long Zigzag(long value) => value >= 0 ? 2 * value : -2 * value - 1;

    private static long Unzigzag(long value) => (value & 1) == 0 ? value / 2 : -(value + 1) / 2;

    private static int Id(long id, BitReader reader) => id is >= 0 and <= int.MaxValue ? (int)id : throw reader.Broken();

    private static GemColor Color(int colorId) => Enum.IsDefined(typeof(GemColor), colorId) ? (GemColor)colorId : throw new FormatException("The share link's code is not a build.");

    private sealed class BitWriter
    {
        private readonly List<bool> _bits = [];

        public void Bit(bool bit) => _bits.Add(bit);

        public void ExpGolomb(long value, int order)
        {
            var shifted = (ulong)value + (1UL << order);
            var length = UnsignedBits - System.Numerics.BitOperations.LeadingZeroCount(shifted);
            for (var i = 0; i < length - 1 - order; i++) _bits.Add(false);
            for (var i = length - 1; i >= 0; i--) _bits.Add(((shifted >> i) & 1) == 1);
        }

        public string Text()
        {
            var text = new System.Text.StringBuilder((_bits.Count + HighestBitOfSymbol) / BitsPerSymbol);
            for (var i = 0; i < _bits.Count; i += BitsPerSymbol)
            {
                var symbol = 0;
                for (var k = 0; k < BitsPerSymbol; k++) symbol = (symbol << 1) | (i + k < _bits.Count && _bits[i + k] ? 1 : 0);
                text.Append(Alphabet[symbol]);
            }
            return text.ToString();
        }
    }

    private sealed class BitReader
    {
        private readonly List<bool> _bits = [];
        private int _at;

        public BitReader(string code)
        {
            foreach (var character in code)
            {
                var index = Alphabet.IndexOf(character);
                if (index < 0) throw new FormatException($"The share link's code has a character it cannot have ('{character}').");
                for (var k = HighestBitOfSymbol; k >= 0; k--) _bits.Add(((index >> k) & 1) == 1);
            }
        }

        public bool Bit() => _at < _bits.Count ? _bits[_at++] : throw Broken();

        public long ExpGolomb(int order)
        {
            var zeros = 0;
            while (!Bit())
            {
                if (++zeros > MaxLeadingZeros) throw Broken();
            }
            var decoded = 1UL;
            for (var i = 0; i < zeros + order; i++) decoded = (decoded << 1) | (Bit() ? 1UL : 0);
            return (long)(decoded - (1UL << order));
        }

        public int Int(int order)
        {
            var value = ExpGolomb(order);
            return value <= int.MaxValue ? (int)value : throw Broken();
        }

        public void End()
        {
            if (_bits.Count - _at >= BitsPerSymbol || _bits.Skip(_at).Any(b => b)) throw Broken();
        }

        public FormatException Broken() => new("The share link's code is cut short or is not a build.");
    }
}
