namespace FellowshipSim.UI.Services;

public interface IBlobStore
{
    Task<string?> ReadAsync(string key, CancellationToken ct = default);

    Task WriteAsync(string key, string text, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);

    Task<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken ct = default);
}
