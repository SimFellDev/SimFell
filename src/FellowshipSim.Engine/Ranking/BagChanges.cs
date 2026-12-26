using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal static class BagChanges
{
    private const int ChangesBetweenYields = 16;

    public static async Task<IReadOnlyList<BuildChange>> OfAsync(IReadOnlyList<BagCandidate> candidates, BagSelection selection, CharacterBuild build,
        IReadOnlyDictionary<Modifier, double> values, CancellationToken ct)
    {
        var changes = new List<BuildChange>(candidates.Count);
        foreach (var candidate in candidates)
        {
            if (changes.Count % ChangesBetweenYields == 0)
            {
                await Task.Yield();
                ct.ThrowIfCancellationRequested();
            }
            changes.Add(candidate.ToChange(selection, build, values));
        }
        return changes;
    }
}
