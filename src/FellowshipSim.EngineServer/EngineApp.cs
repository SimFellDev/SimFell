using System.Security.Cryptography;
using System.Text;
using FellowshipSim.Engine;

namespace FellowshipSim.EngineServer;

public static class EngineApp
{
    private const string EngineKeySetting = "EngineKey";

    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(EngineApp).Assembly.GetName().Name,
        });
        configure?.Invoke(builder);

        var key = builder.Configuration[EngineKeySetting]
            ?? throw new InvalidOperationException("Set EngineKey: the key FellowshipSim.Service sends with each request.");

        builder.AddServiceDefaults();
        builder.Services.AddControllers();
        builder.Services.AddSingleton<ISimEngine, LocalSimEngine>();
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = null);

        var app = builder.Build();
        app.MapDefaultEndpoints();
        app.Use(async (context, next) =>
        {
            if (!KeyMatches(context.Request.Headers.Authorization, key))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next(context);
        });
        app.MapControllers();
        return app;
    }

    private static bool KeyMatches(string? sent, string key) =>
        sent != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes($"Bearer {key}"));
}
