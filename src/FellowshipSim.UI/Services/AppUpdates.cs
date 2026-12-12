using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.UI.Services;

public sealed record AppRelease(Version Version, string Tag, string Url);

public sealed class AppUpdates(HttpClient http, Version? version, AppRelease? pretend = null)
{
    public const string ReleasesRepository = "SimFellDev/SimFell-Releases";

    public const string LatestReleasePage = "https://github.com/" + ReleasesRepository + "/releases/latest";

    private const string TagPrefix = "v";
    private const int ReleaseFieldCount = 3;

    private Task<AppRelease?>? _latest;

    public Version? Version { get; } = version;

    public Task<AppRelease?> LatestAsync() => _latest ??= pretend != null ? Task.FromResult<AppRelease?>(pretend) : ReadLatestAsync();

    public async Task<AppRelease?> NewerAsync() =>
        Version is { } version && await LatestAsync() is { } latest && latest.Version > version ? latest : null;

    public static Version? Parse(string? text) =>
        System.Version.TryParse(text, out var version) && version.Build >= 0 && version.Revision < 0 ? version : null;

    public static Version? VersionOf(string? tag) =>
        tag != null && tag.StartsWith(TagPrefix, StringComparison.Ordinal) ? Parse(tag[TagPrefix.Length..]) : null;

    public static string TagOf(Version version) => TagPrefix + version.ToString(ReleaseFieldCount);

    private async Task<AppRelease?> ReadLatestAsync()
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{ReleasesRepository}/releases/latest");
            request.Headers.UserAgent.ParseAdd("SimFell");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await http.SendAsync(request);
            if (!response.IsSuccessStatusCode) return null;
            var release = await response.Content.ReadFromJsonAsync<GitHubRelease>();
            return VersionOf(release?.TagName) is { } version ? new AppRelease(version, release!.TagName!, release.HtmlUrl ?? LatestReleasePage) : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private sealed record GitHubRelease(
        [property: JsonPropertyName("tag_name")] string? TagName,
        [property: JsonPropertyName("html_url")] string? HtmlUrl);
}
