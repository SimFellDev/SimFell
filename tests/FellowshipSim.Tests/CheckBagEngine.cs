using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

public sealed class CheckBagEngine(CheckBag bag, int sample) : ISimEngine
{
    private readonly Dictionary<string, CheckBag.Row> _rows = RowsByGear(bag);

    public List<RankRequest> Requests { get; } = [];

    private static Dictionary<string, CheckBag.Row> RowsByGear(CheckBag bag)
    {
        var selection = CheckBag.Request(bag.Sim(), 0).Selection;
        return bag.Rows.ToDictionary(r => GearOf(new BagCandidate(r.Choices, 1).Pieces(selection)));
    }

    private static string GearOf(IReadOnlyList<GearPiece> gear) => string.Join(' ', gear.OrderBy(p => p.Slot).Select(p => p.ItemId));

    public Task<RankResult> RankAsync(RankRequest request, IProgress<RankProgress>? progress = null, CancellationToken ct = default)
    {
        Requests.Add(request);
        var worn = new RankRow(null, 0, 0, StatScreen.FightsPerCandidate, 1);
        return Task.FromResult(new RankResult(worn, [.. request.Candidates.Select(c =>
        {
            var row = _rows[GearOf(c.Change.Gear!)];
            return new RankRow(c.Id, row.Samples[sample], row.SampleMargin, StatScreen.FightsPerCandidate, 1);
        })], [], []));
    }

    public Task<IReadOnlyList<string>> GetHeroesAsync(CancellationToken ct = default) => throw new NotSupportedException();

    public Task<AplVocabulary?> GetVocabularyAsync(string hero, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<AplExpressionCheck?> CheckExpressionAsync(string hero, string text, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<AplExpressionCheck?> CheckActionListAsync(string hero, string text, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<AplDocumentActions> ParseActionListAsync(string text, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<AplDocumentText> WriteActionListAsync(IReadOnlyList<AplDocumentAction> actions, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<ReviewArtifacts> ReviewAsync(Stream rawFight, int playerId, IProgress<string>? progress = null, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<ImportedProfile> ImportFightAsync(Stream wholeFight, int playerId, SimcProfile profile, SimSettings settings, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<SimResult> SimulateAsync(SimcProfile profile, SimSettings settings, IProgress<SimProgress>? progress = null, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<AplFightTrace> TraceFightAsync(SimcProfile profile, SimSettings settings, CancellationToken ct = default) => throw new NotSupportedException();
}
