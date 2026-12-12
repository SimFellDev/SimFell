using Foundation;
using WebKit;

namespace FellowshipSim.Desktop;

internal sealed class ReviewSchemeHandler(ReviewPages reviews) : NSObject, IWKUrlSchemeHandler
{
    private const int OkStatusCode = 200;

    [Export("webView:startURLSchemeTask:")]
    public void StartUrlSchemeTask(WKWebView webView, IWKUrlSchemeTask urlSchemeTask)
    {
        var url = urlSchemeTask.Request.Url;
        if (url.AbsoluteString is not { } address || reviews.File(new Uri(address)) is not { } path)
        {
            urlSchemeTask.DidFailWithError(new NSError(NSError.CocoaErrorDomain, (nint)(long)NSCocoaError.FileReadNoSuchFile));
            return;
        }
        using var data = NSData.FromFile(path);
        using var headers = NSDictionary.FromObjectAndKey(new NSString("text/html; charset=utf-8"), new NSString("Content-Type"));
        using var response = new NSHttpUrlResponse(url, OkStatusCode, "HTTP/1.1", headers);
        urlSchemeTask.DidReceiveResponse(response);
        urlSchemeTask.DidReceiveData(data);
        urlSchemeTask.DidFinish();
    }

    [Export("webView:stopURLSchemeTask:")]
    public void StopUrlSchemeTask(WKWebView webView, IWKUrlSchemeTask urlSchemeTask)
    {
    }
}
