using Microsoft.JSInterop;

namespace FellowshipSim.UI.Services;

public static class FileDownloads
{
    public static async Task SaveAsync(IJSRuntime js, string name, string extension, string text)
    {
        await using var module = await js.InvokeAsync<IJSObjectReference>("import", "./_content/FellowshipSim.UI/download.js");
        await module.InvokeVoidAsync("save", FileName(name) + extension, text);
    }

    public static string FileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|']).ToHashSet();
        string file = new string(name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim('.', ' ');
        return file.Length > 0 ? file : "build";
    }
}
