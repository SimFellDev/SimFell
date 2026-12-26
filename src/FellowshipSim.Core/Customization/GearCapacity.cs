using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Customization;

public readonly record struct GearCapacity
{
    public const int ArmorPiecesWithoutGearLines = 6;

    public static IReadOnlyList<GearSlot> ArmorSlots { get; } =
        [GearSlot.Head, GearSlot.Shoulders, GearSlot.Back, GearSlot.Chest, GearSlot.Hands, GearSlot.Legs, GearSlot.Feet];

    private static readonly int OtherSlots = GearSlots.All.Count - ArmorSlots.Count;

    private const int BitsPerGroup = 3, PiecesMask = (1 << BitsPerGroup) - 1, WeaponTreeBits = 2, WeaponTreeMask = (1 << WeaponTreeBits) - 1;

    private static readonly int MostSlots = GameGearData.ModifierSlots.Values.Max();

    private static readonly IReadOnlyList<int> StatEnchantLevels =
    [
        .. GameGearData.StatEnchantRatings.Index().Where(r => r.Index > 0 && r.Item != GameGearData.StatEnchantRatings[r.Index - 1])
            .Select(r => (r.Index + 1) * GameGearData.ItemLevelStep),
    ];

    private static readonly IReadOnlyList<int> ArmorLevels = Levels(Enum.GetValues<ModifierKind>());

    private static readonly IReadOnlyList<int> OtherLevels = Levels([ModifierKind.StatEnchant, ModifierKind.GemPower]);

    private static readonly int ArmorGroups = ArmorLevels.Count * MostSlots;

    private static readonly int WeaponTreeShift = (ArmorGroups + OtherLevels.Count * MostSlots) * BitsPerGroup;

    private static readonly int NecklaceTreeShift = WeaponTreeShift + WeaponTreeBits;

    private readonly UInt128 _packed;

    private GearCapacity(UInt128 packed) => _packed = packed;

    public GearCapacity(int armorPieces, int otherPieces, bool Weapon)
        : this(Full(armor: true) * (UInt128)armorPieces + Full(armor: false) * (UInt128)otherPieces + (UInt128.One << NecklaceTreeShift))
    {
        this.Weapon = Weapon;
    }

    public static GearCapacity Most { get; } = new(ArmorSlots.Count, OtherSlots, Weapon: true);

    public int ArmorPieces => Groups.Where(g => g.Armor).Sum(g => g.Pieces);

    public int Pieces => Groups.Sum(g => g.Pieces);

    public int Slots => Groups.Sum(g => g.Slots);

    public bool Weapon
    {
        get => WeaponTree > 0;
        init => _packed = (_packed & ~((UInt128)WeaponTreeMask << WeaponTreeShift)) | (value ? WeaponTreeOf(GameGearData.TopItemLevel) : UInt128.Zero);
    }

    public int WeaponStatEnchantRating => WeaponTree == 0 ? 0 : WeaponTree + GameGearData.StatEnchantRatings[0];

    public bool NecklaceTree => (_packed >> NecklaceTreeShift & 1) != 0;

    private int WeaponTree => (int)(_packed >> WeaponTreeShift) & WeaponTreeMask;

    public IReadOnlyList<PieceGroup> Groups
    {
        get
        {
            var groups = new List<PieceGroup>();
            for (var group = 0; group * BitsPerGroup < WeaponTreeShift; group++)
            {
                var pieces = (int)(_packed >> group * BitsPerGroup) & PiecesMask;
                if (pieces == 0) continue;
                var armor = group < ArmorGroups;
                var (level, slots) = Math.DivRem(armor ? group : group - ArmorGroups, MostSlots);
                groups.Add(new PieceGroup(armor, slots + 1, (armor ? ArmorLevels : OtherLevels)[level], pieces));
            }
            return groups;
        }
    }

    public static GearCapacity OfPiece(GearSlot slot, int itemLevel, GearRarity rarity)
    {
        var packed = PieceOf(ArmorSlots.Contains(slot), itemLevel, GameGearData.ModifierSlots[rarity]);
        if (slot == GearSlot.Weapon && itemLevel >= GameGearData.WeaponTreeItemLevel) packed += WeaponTreeOf(itemLevel);
        if (slot == GearSlot.Neck && itemLevel >= GameGearData.NecklaceTreeItemLevel) packed += UInt128.One << NecklaceTreeShift;
        return new(packed);
    }

    public static GearCapacity Of(CharacterBuild build)
    {
        if (build.Gear.Count == 0) return new(ArmorPiecesWithoutGearLines, OtherSlots, build.WeaponAbilityId != 0);
        var otherLegendaries = build.LegendaryItemIds.Except(build.Gear.Select(p => p.ItemId)).Select(id => GearItem.Find(build.Hero, id)?.Kind).ToList();
        var sum = default(GearCapacity);
        foreach (var slot in GearSlots.All)
        {
            if (otherLegendaries.Contains(GearSlots.Kind(slot))) continue;
            var piece = build.Gear.FirstOrDefault(p => p.Slot == slot);
            sum += piece == null
                ? OfPiece(slot, GameGearData.TopItemLevel, GearRarity.Regal)
                : OfPiece(slot, piece.ItemLevel, piece.Rarity);
        }
        return build.WeaponAbilityId == 0 ? sum with { Weapon = false } : sum;
    }

    public static GearCapacity operator +(GearCapacity left, GearCapacity right) => new(left._packed + right._packed);

    private static IReadOnlyList<int> Levels(IEnumerable<ModifierKind> kinds) =>
        [.. kinds.Select(k => GameGearData.ModifierItemLevels[k]).Concat(StatEnchantLevels).Append(0).Distinct().Order()];

    private static UInt128 PieceOf(bool armor, int itemLevel, int slots)
    {
        if (slots == 0) return UInt128.Zero;
        var level = (armor ? ArmorLevels : OtherLevels).Count(l => l <= itemLevel) - 1;
        return UInt128.One << ((armor ? 0 : ArmorGroups) + level * MostSlots + slots - 1) * BitsPerGroup;
    }

    private static UInt128 Full(bool armor) => PieceOf(armor, GameGearData.TopItemLevel, MostSlots);

    private static UInt128 WeaponTreeOf(int itemLevel) =>
        (UInt128)(GearLevels.StatEnchantRating(itemLevel) - GameGearData.StatEnchantRatings[0]) << WeaponTreeShift;
}
