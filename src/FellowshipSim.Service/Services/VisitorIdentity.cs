using System.Security.Claims;
using FellowshipSim.UI.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;

namespace FellowshipSim.Service.Services;

public static class VisitorIdentity
{
    public const string ClaimType = "simfell:visitor";
    public const string CookieName = "simfell_visitor";
    private const int CookieLifetimeDays = 400;

    public static void ConfigureCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromDays(CookieLifetimeDays);
        options.SlidingExpiration = true;
    }

    public static async Task IssueAsync(HttpContext context, RequestDelegate next)
    {
        if (IdOf(context.User) != null)
        {
            var current = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (current is { Succeeded: true, Properties.IsPersistent: false })
            {
                await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, current.Principal!,
                    new AuthenticationProperties { IsPersistent = true });
            }
        }
        else
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimType, Guid.NewGuid().ToString("N"))], CookieAuthenticationDefaults.AuthenticationScheme));
            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, user, new AuthenticationProperties { IsPersistent = true });
            context.User = user;
        }
        await next(context);
    }

    public static string? IdOf(ClaimsPrincipal user) => user.FindFirst(ClaimType)?.Value;

    public static Visitor Of(AuthenticationStateProvider authentication)
    {
        var state = authentication.GetAuthenticationStateAsync();
        if (!state.IsCompletedSuccessfully) throw new InvalidOperationException("The visitor is not known yet.");
        var id = IdOf(state.Result.User) ?? throw new InvalidOperationException("The request has no visitor cookie.");
        return new Visitor(id, OwnsDataFolder: false);
    }
}
