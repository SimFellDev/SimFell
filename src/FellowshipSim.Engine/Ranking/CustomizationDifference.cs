using FellowshipSim.Core;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record CustomizationDifference(IReadOnlyList<CustomizationCount> Removed, IReadOnlyList<CustomizationCount> Added)
{
    private readonly record struct Customization(CustomizationKind Kind, int Id);

    public static CustomizationDifference Of(CharacterBuild before, CharacterBuild after)
    {
        var left = CountsOf(before);
        var right = CountsOf(after);
        var changes = left.Keys.Union(right.Keys).OrderBy(c => c.Kind).ThenBy(c => c.Id)
            .Select(c => new CustomizationCount(c.Kind, c.Id, right.GetValueOrDefault(c) - left.GetValueOrDefault(c))).ToList();
        return new([.. changes.Where(c => c.Count < 0).Select(c => c with { Count = -c.Count })], [.. changes.Where(c => c.Count > 0)]);
    }

    public static IReadOnlyList<CustomizationCount> All(CharacterBuild build) =>
        [.. CountsOf(build).OrderBy(c => c.Key.Kind).ThenByDescending(c => c.Value).ThenBy(c => c.Key.Id).Select(c => new CustomizationCount(c.Key.Kind, c.Key.Id, c.Value))];

    public static BuildChange ChangeOf(CharacterBuild before, CharacterBuild after)
    {
        var (left, right) = (new BuildModifiers(before).All(), new BuildModifiers(after).All());
        IReadOnlyList<ModifierChange> modifiers =
        [
            .. left.Keys.Union(right.Keys).Select(m => new ModifierChange(m, right.GetValueOrDefault(m) - left.GetValueOrDefault(m)))
                .Where(c => c.Count != 0).OrderBy(c => c.Count),
        ];
        var (enchantsBefore, enchantsAfter) = (ProtectiveEnchantsOf(before), ProtectiveEnchantsOf(after));
        return new BuildChange(
            Modifiers: modifiers.Count > 0 ? modifiers : null,
            SocketedGemIds: before.SocketedGemIds.SequenceEqual(after.SocketedGemIds) ? null : after.SocketedGemIds,
            ProtectiveEnchantIds: enchantsBefore.Order().SequenceEqual(enchantsAfter.Order()) ? null : enchantsAfter);
    }

    public static IReadOnlyList<int> ProtectiveEnchantsOf(CharacterBuild build) =>
        [.. build.Augmentations.Where(a => a.Rank > 0 && Catalog.CreateAugmentation(a.Id, 1) is ProtectiveEnchant).Select(a => a.Id).Distinct()];

    private static Dictionary<Customization, int> CountsOf(CharacterBuild build)
    {
        var counts = build.SocketedGemIds.GroupBy(id => id).ToDictionary(g => new Customization(CustomizationKind.Gems, g.Key), g => g.Count());
        foreach (var (modifier, count) in new BuildModifiers(build).All()) counts[new(CustomizationKinds.Of(modifier.Kind), modifier.Id)] = count;
        foreach (var id in ProtectiveEnchantsOf(build)) counts[new(CustomizationKind.ProtectiveEnchants, id)] = 1;
        return counts;
    }
}
