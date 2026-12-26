using FellowshipSim.Core.Customization;

namespace FellowshipSim.Engine.Ranking;

public interface IModifierValueStore
{
    Task<IReadOnlyDictionary<Modifier, double>?> FindAsync(string key, CancellationToken ct = default);

    Task SaveAsync(string key, IReadOnlyDictionary<Modifier, double> values, CancellationToken ct = default);
}
