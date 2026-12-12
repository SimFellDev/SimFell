using System.Net;
using FellowshipSim.Logs;
using FellowshipSim.Service;
using FellowshipSim.Service.Services;
using FellowshipSim.UI.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FellowshipSim.Tests.Services;

public sealed class VisitorCookieTests : IAsyncLifetime
{
    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-service-{Guid.NewGuid():N}");
    private WebApplication _app = null!;
    private HttpClient _http = null!;

    public async Task InitializeAsync()
    {
        _app = ServiceApp.Build([$"--DataDirectory={_data}"], b => b.WebHost.UseTestServer());
        await _app.StartAsync();
        _http = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }

    [Fact]
    public async Task The_First_Request_Sets_A_Visitor_Cookie_And_The_Cookie_Keeps_The_Visitor()
    {
        var cookie = await NewVisitorCookieAsync();

        using var again = await GetAsync("/reviews/none.html", cookie);
        Assert.False(again.Headers.Contains("Set-Cookie"));
        Assert.Equal(VisitorId(cookie), VisitorId(cookie));
        Assert.Matches("^[0-9a-f]{32}$", VisitorId(cookie));
    }

    [Fact]
    public async Task A_Cookie_That_Ends_With_The_Browser_Is_Issued_Again_For_The_Same_Visitor()
    {
        var options = _app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var user = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(VisitorIdentity.ClaimType, "0123456789abcdef0123456789abcdef")], CookieAuthenticationDefaults.AuthenticationScheme));
        var session = new Microsoft.AspNetCore.Authentication.AuthenticationTicket(user,
            new Microsoft.AspNetCore.Authentication.AuthenticationProperties { IsPersistent = false, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(1) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        var cookie = $"{VisitorIdentity.CookieName}={Uri.EscapeDataString(options.TicketDataFormat.Protect(session))}";

        using var response = await GetAsync("/reviews/none.html", cookie);
        var setCookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(VisitorIdentity.CookieName + "="));
        Assert.Contains("expires=", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("0123456789abcdef0123456789abcdef", VisitorId(setCookie.Split(';')[0]));
    }

    [Fact]
    public async Task A_Reviews_Files_Are_Found_Only_For_The_Visitor_Who_Ran_It()
    {
        var ownerCookie = await NewVisitorCookieAsync();
        var otherCookie = await NewVisitorCookieAsync();
        Assert.NotEqual(VisitorId(ownerCookie), VisitorId(otherCookie));
        var summary = new ReviewSummary(ReplayLibrary.ReviewId("aaaa", 1, 2), "aaaa", 1, "Fight", null, 2, "Player", "Rime",
            1, 1, 1, 1, 100, 100, 0, DateTime.UtcNow);
        _app.Services.GetRequiredService<ReplayLibrary>().Save(new ReviewArtifacts(summary, "{}"u8.ToArray(), "<html>review</html>", "", "hits", "{}"));
        await _app.Services.GetRequiredService<VisitorReviews>().AddAsync(new Visitor(VisitorId(ownerCookie), OwnsDataFolder: false), summary);

        using (var page = await GetAsync($"/reviews/{summary.HtmlFile}", ownerCookie))
        {
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Equal("<html>review</html>", await page.Content.ReadAsStringAsync());
        }
        using (var hits = await GetAsync($"/reviews/{summary.Id}.hits.csv", ownerCookie)) Assert.Equal(HttpStatusCode.OK, hits.StatusCode);
        using (var findings = await GetAsync($"/reviews/{summary.Id}.findings.json", ownerCookie)) Assert.Equal(HttpStatusCode.OK, findings.StatusCode);
        using (var other = await GetAsync($"/reviews/{summary.HtmlFile}", otherCookie)) Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        using (var none = await GetAsync($"/reviews/{summary.HtmlFile}", null)) Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
    }

    private async Task<string> NewVisitorCookieAsync()
    {
        using var response = await GetAsync("/reviews/none.html", null);
        var setCookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(VisitorIdentity.CookieName + "="));
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        var expires = Assert.Single(setCookie.Split(';').Select(p => p.Trim()), p => p.StartsWith("expires=", StringComparison.OrdinalIgnoreCase));
        Assert.True(DateTimeOffset.Parse(expires["expires=".Length..]) > DateTimeOffset.UtcNow.AddDays(399));
        return setCookie.Split(';')[0];
    }

    private async Task<HttpResponseMessage> GetAsync(string path, string? cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (cookie != null) request.Headers.Add("Cookie", cookie);
        return await _http.SendAsync(request);
    }

    private string VisitorId(string cookie)
    {
        var options = _app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = options.TicketDataFormat.Unprotect(Uri.UnescapeDataString(cookie[(cookie.IndexOf('=') + 1)..]));
        return VisitorIdentity.IdOf(ticket!.Principal)!;
    }
}
