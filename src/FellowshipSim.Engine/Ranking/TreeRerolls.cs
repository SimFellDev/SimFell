using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class TreeRerolls
{
    public static TreeReroll Of(CharacterBuild before, CharacterBuild after)
    {
        if (!CustomizationDifference.ProtectiveEnchantsOf(before).Order().SequenceEqual(CustomizationDifference.ProtectiveEnchantsOf(after).Order())) return TreeReroll.Necklace;
        return GearHoldsTheChange(before, after) ? TreeReroll.None : TreeReroll.Weapon;
    }

    private static bool GearHoldsTheChange(CharacterBuild before, CharacterBuild after)
    {
        var capacity = GearCapacity.Of(before);
        if (!capacity.Weapon) return true;
        var (left, right) = (new BuildModifiers(before).All(), new BuildModifiers(after).All());
        var kept = left.Keys.Intersect(right.Keys).ToLookup(m => EnchantSlots.Of(m.Kind));
        var gear = capacity with { Weapon = false };
        for (var aspects = 0; aspects <= MostKept(EnchantSlot.Aspects); aspects++)
        {
            for (var sigils = 0; sigils <= MostKept(EnchantSlot.Sigils); sigils++)
            {
                for (var enchants = 0; enchants <= MostKept(EnchantSlot.StatEnchants); enchants++)
                {
                    var tree = new TreeChoices(aspects, sigils, enchants);
                    if (GearHolds(left, tree, gear) && GearHolds(right, tree, gear)) return true;
                }
            }
        }
        return false;

        int MostKept(EnchantSlot slot) => Math.Min(GearFit.WeaponLimit(slot, capacity), kept[slot].Count());
    }

    private static bool GearHolds(IReadOnlyDictionary<Modifier, int> counts, TreeChoices tree, GearCapacity gear) =>
        GearFit.Fits(slot => counts.Where(c => EnchantSlots.Of(c.Key.Kind) == slot).Sum(c => c.Value) - tree.Of(slot), gear);

    private readonly record struct TreeChoices(int Aspects, int Sigils, int StatEnchants)
    {
        public int Of(EnchantSlot slot) => slot switch
        {
            EnchantSlot.Aspects => Aspects,
            EnchantSlot.Sigils => Sigils,
            EnchantSlot.StatEnchants => StatEnchants,
            _ => 0,
        };
    }
}
