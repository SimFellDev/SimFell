using System.Text.Json;
using FellowshipSim.Engine;
using Microsoft.AspNetCore.Mvc;

namespace FellowshipSim.EngineServer.Controllers;

[ApiController]
public sealed class ReplayController(ISimEngine engine, ILogger<ReplayController> log) : ControllerBase
{
    [HttpGet("heroes")]
    public async Task<IActionResult> Heroes(CancellationToken ct) => Ok(await engine.GetHeroesAsync(ct));

    [HttpPost("reviews")]
    public async Task<IActionResult> Review([FromQuery] int playerId, CancellationToken ct)
    {
        try
        {
            return Ok(await engine.ReviewAsync(Request.Body, playerId, ct: ct));
        }
        catch (SimEngineException ex)
        {
            return BadRequest(new EngineErrorReply(ex.Message));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Replay review of player {Player} failed", playerId);
            return StatusCode(StatusCodes.Status500InternalServerError, new EngineErrorReply($"{ex.GetType().Name}: {ex.Message}"));
        }
    }

    [HttpPost("imports")]
    [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue)]
    public async Task<IActionResult> Import([FromQuery] int playerId, IFormFile? fight, [FromForm] string? request, CancellationToken ct)
    {
        SimRequest? sim;
        try
        {
            sim = request == null ? null : JsonSerializer.Deserialize<SimRequest>(request, JsonSerializerOptions.Web);
        }
        catch (JsonException ex)
        {
            return BadRequest(new EngineErrorReply($"The import's request is no sim request: {ex.Message}"));
        }
        if (fight == null || sim?.Profile == null || sim.Settings == null) return BadRequest(new EngineErrorReply("An import needs a fight and a profile."));
        await using var body = fight.OpenReadStream();
        return Ok(await engine.ImportFightAsync(body, playerId, sim.Profile, sim.Settings, ct));
    }
}
