using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public readonly record struct BagCandidate(ulong Choices, int Combinations)
{
    public const int MostOptions = 1 << BitsPerSlot;

    internal const int BitsPerSlot = 4;

    public static ulong Choice(GearSlot slot, int option) => (ulong)option << BitsPerSlot * (int)slot;

    public int Option(GearSlot slot) => (int)(Choices >> BitsPerSlot * (int)slot) & (MostOptions - 1);

    public IReadOnlyList<GearPiece> Pieces(BagSelection selection)
    {
        var candidate = this;
        return
        [
            .. selection.Options.Select(o => o.Value[candidate.Option(o.Key)])
                .Concat(selection.Worn.Where(p => !selection.Options.ContainsKey(p.Slot))).OrderBy(p => p.Slot),
        ];
    }

    public BuildChange ToChange(BagSelection selection, CharacterBuild build, IReadOnlyDictionary<Modifier, double> values)
    {
        var change = new BuildChange(Gear: Pieces(selection));
        var changed = change.ApplyTo(build);
        var before = GearCapacity.Of(build);
        var after = GearCapacity.Of(changed);
        if (after == before) return change;
        var modifiers = DropCandidates.ModifiersFor(changed, before, after, values);
        return change with
        {
            Modifiers = modifiers.Count == 0 ? null : modifiers,
            ProtectiveEnchantIds = before.NecklaceTree && !after.NecklaceTree ? [] : null,
        };
    }
}
