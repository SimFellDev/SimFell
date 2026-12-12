using System.Text.Json;
using System.Threading.Channels;
using FellowshipSim.Engine;
using Microsoft.AspNetCore.Mvc;

namespace FellowshipSim.EngineServer.Controllers;

[ApiController]
public sealed class SimController(ISimEngine engine, ILogger<SimController> log) : ControllerBase
{
    private const int ProgressIntervalMs = 100;

    [HttpPost("sims")]
    public async Task Simulate([FromBody] SimRequest request)
    {
        var ct = HttpContext.RequestAborted;
        if (request.Settings.Iterations <= 0 || request.Settings.DurationSeconds <= 0 || !(request.Settings.TargetError >= 0) ||
            !double.IsFinite(request.Settings.TargetError))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsJsonAsync(new EngineErrorReply("A sim needs at least one fight, a duration above 0 seconds and a target error of at least 0."), ct);
            return;
        }

        Response.ContentType = SimStreamLine.ContentType;
        var reports = Channel.CreateBounded<SimProgress>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        var sim = engine.SimulateAsync(request.Profile, request.Settings, new ChannelProgress(reports.Writer), ct);
        _ = sim.ContinueWith(_ => reports.Writer.TryComplete(), TaskScheduler.Default);

        await foreach (var progress in reports.Reader.ReadAllAsync(ct))
        {
            await WriteLine(new SimStreamLine(Progress: progress), ct);
            await Task.Delay(ProgressIntervalMs, ct);
        }

        SimStreamLine last;
        try
        {
            last = new SimStreamLine(Result: await sim);
        }
        catch (SimEngineException exception)
        {
            last = new SimStreamLine(Error: exception.Message);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogError(exception, "Sim of {Hero} failed", request.Profile.Build.Hero);
            last = new SimStreamLine(Error: $"{exception.GetType().Name}: {exception.Message}");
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


    private async Task WriteLine(SimStreamLine line, CancellationToken ct)
    {
        await Response.Body.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(line, SimStreamLine.Json), ct);
        await Response.Body.WriteAsync("\n"u8.ToArray(), ct);
        await Response.Body.FlushAsync(ct);
    }

    private sealed class ChannelProgress(ChannelWriter<SimProgress> writer) : IProgress<SimProgress>
    {
        public void Report(SimProgress value) => writer.TryWrite(value);
    }
}
