using FellowshipSim.Logs;
using Microsoft.JSInterop;

namespace FellowshipSim.Web;

public sealed class BrowserDataFolder(IJSRuntime jsRuntime)
{
    public const string Root = "/simfell";

    public const int KeptReviews = 10;

    private readonly record struct FileStamp(long Length, DateTime Written);

    private static readonly string[] NotKept = [$"{DataFolderNames.FightsFolder}/", $"{DataFolderNames.ScriptsFolder}/", DataFolderNames.SettingsFile];

    private static readonly TimeSpan SaveEvery = TimeSpan.FromSeconds(2);

    private readonly Dictionary<string, FileStamp> _copied = new(StringComparer.Ordinal);
    private IJSObjectReference? _storage;

    private async Task<IJSObjectReference> StorageAsync() =>
        _storage ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", "./storage.jsRuntime");

    public async Task RestoreAsync()
    {
        Directory.CreateDirectory(Root);
        var storage = await StorageAsync();
        foreach (var key in await storage.InvokeAsync<string[]>("list"))
        {
            if (NotKept.Any(key.StartsWith))
            {
                await storage.InvokeVoidAsync("remove", key);
                continue;
            }
            if (await storage.InvokeAsync<string?>("read", key) is not { } text || PathOf(key) is not { } path) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text);
            _copied[key] = Stamp(path);
        }
    }

    public void KeepSaving() => _ = SaveLoopAsync();

    private async Task SaveLoopAsync()
    {
        while (true)
        {
            await Task.Delay(SaveEvery);
            try
            {
                await SaveAsync();
            }
            catch (Exception exception) when (exception is IOException or JSException)
            {
                Console.Error.WriteLine($"SimFell could not save its files in the browser: {exception.Message}");
            }
        }
    }

    public async Task SaveAsync()
    {
        Prune();
        var storage = await StorageAsync();
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(Root, DataFolderNames.AllFilesPattern, SearchOption.AllDirectories))
        {
            var key = Path.GetRelativePath(Root, path).Replace('\\', '/');
            present.Add(key);
            var stamp = Stamp(path);
            if (_copied.TryGetValue(key, out var copied) && copied == stamp) continue;
            await storage.InvokeVoidAsync("write", key, await File.ReadAllTextAsync(path));
            _copied[key] = stamp;
        }
        foreach (var key in _copied.Keys.Where(k => !present.Contains(k)).ToList())
        {
            await storage.InvokeVoidAsync("remove", key);
            _copied.Remove(key);
        }
    }

    private static void Prune()
    {
        foreach (var path in NotKept.Select(p => Path.Combine(Root, p)))
        {
            if (File.Exists(path)) File.Delete(path);
            else if (Directory.Exists(path)) foreach (var file in new DirectoryInfo(path).GetFiles()) file.Delete();
        }
        var reviews = new DirectoryInfo(Path.Combine(Root, DataFolderNames.ReviewsFolder));
        if (!reviews.Exists) return;
        foreach (var old in reviews.GetFiles(DataFolderNames.AllFilesPattern + DataFolderNames.SummarySuffix).OrderByDescending(f => f.LastWriteTimeUtc).Skip(KeptReviews))
        {
            var id = old.Name[..^DataFolderNames.SummarySuffix.Length];
            foreach (var file in reviews.GetFiles($"{id}.*")) file.Delete();
        }
    }

    private static FileStamp Stamp(string path)
    {
        var file = new FileInfo(path);
        return new FileStamp(file.Length, file.LastWriteTimeUtc);
    }

    private static string? PathOf(string key)
    {
        var path = Path.GetFullPath(Path.Combine(Root, key));
        return path.StartsWith(Root + "/", StringComparison.Ordinal) ? path : null;
    }
}
