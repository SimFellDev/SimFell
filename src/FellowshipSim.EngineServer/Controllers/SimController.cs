using System.Text.Json;
using System.Threading.Channels;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using Microsoft.AspNetCore.Mvc;

namespace FellowshipSim.EngineServer.Controllers;

[ApiController]
public sealed class SimController(ISimEngine engine, ILogger<SimController> log) : ControllerBase
{
    private const int ProgressIntervalMs = 100;

    [HttpPost("sims")]
    public Task Simulate([FromBody] SimRequest request) =>
        StreamAsync<SimProgress, SimResult>(request.Profile, request.Settings,
            (progress, ct) => engine.SimulateAsync(request.Profile, request.Settings, progress, ct),
            (progress, result, error) => new SimStreamLine(progress, result, error));

    [HttpPost("rankings")]
    [DisableRequestSizeLimit]
    public Task Rank([FromBody] RankRequest request) =>
        StreamAsync<RankProgress, RankResult>(request.Base, request.Settings,
            (progress, ct) => engine.RankAsync(request, progress, ct),
            (progress, result, error) => new RankStreamLine(progress, result, error));

    private async Task StreamAsync<TProgress, TResult>(SimcProfile profile, SimSettings settings,
        Func<IProgress<TProgress>, CancellationToken, Task<TResult>> run, Func<TProgress?, TResult?, string?, StreamLine<TProgress, TResult>> line)
        where TProgress : class where TResult : class
    {
        var ct = HttpContext.RequestAborted;
        if (settings.Iterations <= 0 || settings.DurationSeconds <= 0 || !(settings.TargetError >= 0) || !double.IsFinite(settings.TargetError))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsJsonAsync(new EngineErrorReply("A sim needs at least one fight, a duration above 0 seconds and a target error of at least 0."), ct);
            return;
        }

        Response.ContentType = SimStreamLine.ContentType;
        var reports = Channel.CreateBounded<TProgress>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        var sim = run(new ChannelProgress<TProgress>(reports.Writer), ct);
        _ = sim.ContinueWith(_ => reports.Writer.TryComplete(), TaskScheduler.Default);

        await foreach (var progress in reports.Reader.ReadAllAsync(ct))
        {
            await WriteLine(line(progress, null, null), ct);
            await Task.Delay(ProgressIntervalMs, ct);
        }

        StreamLine<TProgress, TResult> last;
        try
        {
            last = line(null, await sim, null);
        }
        catch (SimEngineException exception)
        {
            last = line(null, null, exception.Message);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogError(exception, "Sim of {Hero} failed", profile.Build.Hero);
            last = line(null, null, $"{exception.GetType().Name}: {exception.Message}");
        }
        await WriteLine(last, ct);
    }

    [HttpPost("sims/trace")]
    public async Task<IActionResult> Trace([FromBody] SimRequest request, CancellationToken ct)
    {
        if (request.Settings.DurationSeconds <= 0) return BadRequest(new EngineErrorReply("A fight needs a duration above 0 seconds."));
        try
        {
            var trace = await engine.TraceFightAsync(request.Profile, request.Settings, ct);
            return Content(JsonSerializer.Serialize(trace, SimChunks.Json), "application/json");
        }
        catch (SimEngineException exception)
        {
            return BadRequest(new EngineErrorReply(exception.Message));
        }
    }


    private async Task WriteLine(object line, CancellationToken ct)
    {
        await Response.Body.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(line, line.GetType(), SimStreamLine.Json), ct);
        await Response.Body.WriteAsync("\n"u8.ToArray(), ct);
        await Response.Body.FlushAsync(ct);
    }

    private sealed class ChannelProgress<TProgress>(ChannelWriter<TProgress> writer) : IProgress<TProgress>
    {
        public void Report(TProgress value) => writer.TryWrite(value);
    }
}
