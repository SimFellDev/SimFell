using FellowshipSim.Logs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Desktop;

public sealed class ReviewPages(ReplayLibrary library) : IReviewPages
{
#if MACCATALYST
    public const string Scheme = "simfell-review";
    public const string Host = "reviews";
    private const string Root = Scheme + "://" + Host + "/";
#else
    public const string Host = "reviews.fellowshipsim.local";
    private const string Root = "https://" + Host + "/";
#endif

    public string Directory => library.ReviewsDirectory;

    public string Url(string htmlFile) => Root + Uri.EscapeDataString(htmlFile);

    public string? File(Uri url)
    {
        if (!url.AbsoluteUri.StartsWith(Root, StringComparison.OrdinalIgnoreCase))
            return null;
        string name = Path.GetFileName(Uri.UnescapeDataString(url.AbsolutePath));
        string path = Path.Combine(Directory, name);
        return name.Length > 0 && System.IO.File.Exists(path) ? path : null;
    }
}
