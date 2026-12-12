using System.Text.Json;
using FellowshipSim.Logs;
using FellowshipSim.UI.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace FellowshipSim.Web;

public sealed class BrowserSignInLauncher(IJSRuntime jsRuntime, NavigationManager navigation) : ISignInLauncher
{
    private const string Key = "simfell.signin";
    private const string LocalSiteAddress = "http://127.0.0.1:5000/";

    public async Task<LogsUserToken?> SignInAsync(HttpClient http, string returnTo, CancellationToken ct)
    {
        var verifier = FellowshipLogsSignIn.NewVerifier();
        var state = FellowshipLogsSignIn.NewState();
        var redirect = navigation.BaseUri.StartsWith(LocalSiteAddress, StringComparison.Ordinal)
            ? FellowshipLogsSignIn.LocalSiteRedirect
            : FellowshipLogsSignIn.SiteRedirect;
        await jsRuntime.InvokeVoidAsync("sessionStorage.setItem", ct, Key, JsonSerializer.Serialize(new PendingSignIn(verifier, state, redirect, returnTo)));
        navigation.NavigateTo(FellowshipLogsSignIn.AuthorizeUri(redirect, verifier, state), forceLoad: true);
        return null;
    }

    public async Task<PendingSignIn?> TakePendingAsync()
    {
        var json = await jsRuntime.InvokeAsync<string?>("sessionStorage.getItem", Key);
        await jsRuntime.InvokeVoidAsync("sessionStorage.removeItem", Key);
        return json == null ? null : JsonSerializer.Deserialize<PendingSignIn>(json);
    }
}
