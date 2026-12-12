using FellowshipSim.Core.APL;
using FellowshipSim.Engine;
using Microsoft.AspNetCore.Mvc;

namespace FellowshipSim.EngineServer.Controllers;

[ApiController]
[Route("apl")]
public sealed class AplController(ISimEngine engine) : ControllerBase
{
    [HttpGet("heroes/{hero}/vocabulary")]
    public async Task<IActionResult> Vocabulary(string hero, CancellationToken ct) =>
        await engine.GetVocabularyAsync(hero, ct) is { } vocabulary ? Ok(vocabulary) : NotFound(new EngineErrorReply($"No hero named {hero}."));

    [HttpPost("heroes/{hero}/check")]
    public async Task<IActionResult> Check(string hero, [FromBody] AplText request, CancellationToken ct) =>
        await engine.CheckExpressionAsync(hero, request.Text ?? "", ct) is { } check ? Ok(check) : NotFound(new EngineErrorReply($"No hero named {hero}."));

    [HttpPost("heroes/{hero}/check-list")]
    public async Task<IActionResult> CheckList(string hero, [FromBody] AplText request, CancellationToken ct) =>
        await engine.CheckActionListAsync(hero, request.Text ?? "", ct) is { } check ? Ok(check) : NotFound(new EngineErrorReply($"No hero named {hero}."));

    [HttpPost("parse")]
    public async Task<IActionResult> ParseText([FromBody] AplText request, CancellationToken ct)
    {
        try
        {
            return Ok(await engine.ParseActionListAsync(request.Text ?? "", ct));
        }
        catch (SimEngineException exception)
        {
            return BadRequest(new EngineErrorReply(exception.Message));
        }
    }

    [HttpPost("write")]
    public async Task<IActionResult> Write([FromBody] AplDocumentActions request, CancellationToken ct) =>
        Ok(await engine.WriteActionListAsync(request.Actions, ct));
}
