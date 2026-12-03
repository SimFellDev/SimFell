using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public interface ISimEngine
{
    Task<IReadOnlyList<string>> GetHeroesAsync(CancellationToken ct = default);

    Task<AplVocabulary?> GetVocabularyAsync(string hero, CancellationToken ct = default);

    Task<AplExpressionCheck?> CheckExpressionAsync(string hero, string text, CancellationToken ct = default);

    Task<AplExpressionCheck?> CheckActionListAsync(string hero, string text, CancellationToken ct = default);

    Task<AplDocumentActions> ParseActionListAsync(string text, CancellationToken ct = default);

    Task<AplDocumentText> WriteActionListAsync(IReadOnlyList<AplDocumentAction> actions, CancellationToken ct = default);

    Task<ReviewArtifacts> ReviewAsync(Stream rawFight, int playerId, IProgress<string>? progress = null, CancellationToken ct = default);

    Task<ImportedProfile> ImportFightAsync(Stream wholeFight, int playerId, SimcProfile profile, SimSettings settings,
        CancellationToken ct = default);

    Task<SimResult> SimulateAsync(SimcProfile profile, SimSettings settings, IProgress<SimProgress>? progress = null,
        CancellationToken ct = default);

    Task<AplFightTrace> TraceFightAsync(SimcProfile profile, SimSettings settings, CancellationToken ct = default);
}
