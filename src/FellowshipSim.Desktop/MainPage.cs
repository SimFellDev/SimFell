using FellowshipSim.UI.Shell;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.AspNetCore.Components.WebView.Maui;
#if WINDOWS
using Microsoft.Web.WebView2.Core;
#endif

namespace FellowshipSim.Desktop;

public sealed class MainPage : ContentPage
{
    private readonly ReviewPages _reviews;

    public MainPage(ReviewPages reviews)
    {
        _reviews = reviews;
        var view = new BlazorWebView { HostPage = "wwwroot/index.html" };
        view.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(DesktopShell) });
#if MACCATALYST
        view.BlazorWebViewInitializing += (_, e) =>
            e.Configuration.SetUrlSchemeHandler(new ReviewSchemeHandler(reviews), ReviewPages.Scheme);
#endif
#if WINDOWS
        view.BlazorWebViewInitialized += (_, e) =>
            e.WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(ReviewPages.Host, reviews.Directory,
                CoreWebView2HostResourceAccessKind.Allow);
#endif
        view.UrlLoading += OnUrlLoading;
        Content = view;
    }

    private void OnUrlLoading(object? sender, UrlLoadingEventArgs loading)
    {
        if (_reviews.File(loading.Url) is not { } path)
            return;
#if MACCATALYST
        loading.UrlLoadingStrategy = UrlLoadingStrategy.OpenInWebView;
#else
        loading.UrlLoadingStrategy = UrlLoadingStrategy.CancelLoad;
        _ = Launcher.OpenAsync(new OpenFileRequest(Path.GetFileName(path), new ReadOnlyFile(path)));
#endif
    }
}
