using System.Text.Json;
using FellowshipSim.Engine;
using Microsoft.AspNetCore.Mvc;

namespace FellowshipSim.EngineServer.Controllers;

/// <summary>The heroes the engine simulates, replay reviews of logged fights, and profiles imported from them.</summary>
[ApiController]
public sealed class ReplayController(ISimEngine engine, ILogger<ReplayController> log) : ControllerBase
{
    /// <summary>The heroes the engine can replay and write action lists for.</summary>
    [HttpGet("heroes")]
    public async Task<IActionResult> Heroes(CancellationToken ct) => Ok(await engine.GetHeroesAsync(ct));

    /// <summary>
    /// Replays one player of a raw fight (the request body, as downloaded from FellowshipLogs) and returns the review's
    /// files.
    /// </summary>
    [HttpPost("reviews")]
    public async Task<IActionResult> Review([FromQuery] int playerId, CancellationToken ct)
    {
        try
        {
            return Ok(await engine.ReviewAsync(Request.Body, playerId, ct: ct));
        }
        catch (SimEngineException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Replay review of player {Player} failed", playerId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = $"{ex.GetType().Name}: {ex.Message}" });
        }
    }

    /// <summary>
    /// The profile of a <see cref="SimRequest"/> (the form value <c>request</c>, as JSON) in a whole-fight file (the form file
    /// <c>fight</c>) as one player: an <see cref="ImportedProfile"/>, with the problem of a fight the readers cannot read. A
    /// request with no fight or no profile is refused (400).
    /// </summary>
    [HttpPost("imports")]
    // The whole-fight files of data/fights are up to 99 MB, near the form's default limit of 128 MB; the engine server has no
    // body limit, as a review's has none.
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
            return BadRequest(new { error = $"The import's request is no sim request: {ex.Message}" });
        }
        if (fight == null || sim?.Profile == null || sim.Settings == null) return BadRequest(new { error = "An import needs a fight and a profile." });
        await using var body = fight.OpenReadStream();
        return Ok(await engine.ImportFightAsync(body, playerId, sim.Profile, sim.Settings, ct));
    }
}
