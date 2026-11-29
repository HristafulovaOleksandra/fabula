using Fabula.Api.Auth;
using Fabula.Api.Tts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fabula.Api.Controllers;

public record VoicesDto(IReadOnlyList<VoiceDto> Characters, string Narrator, string Words);

[ApiController]
[Authorize]
[Route("api/tts")]
public class TtsController(TtsCache cache) : ControllerBase
{
    [HttpGet("voices")]
    public ActionResult<VoicesDto> VoiceList() => Ok(new VoicesDto(Voices.Characters, Voices.Narrator, Voices.Words));

    [HttpGet]
    [EnableRateLimiting(RateLimits.Tts)]
    public async Task<IActionResult> Speak([FromQuery] string? text, [FromQuery] string? voice, [FromQuery] bool slow, CancellationToken cancellationToken)
    {
        var normalized = TtsCache.Normalize(text ?? "");
        var chosen = string.IsNullOrEmpty(voice) ? Voices.Words : voice;
        if (normalized.Length == 0 || normalized.Length > Voices.MaxTextLength)
        {
            return ValidationProblem($"Текст для озвучки має містити від 1 до {Voices.MaxTextLength} символів.");
        }

        if (!Voices.IsKnown(chosen))
        {
            return ValidationProblem("Невідомий голос.");
        }

        var path = await cache.GetAsync(normalized, chosen, slow ? Voices.SlowSpeed : 1, cancellationToken);
        if (path is null)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, detail: "Озвучка зараз недоступна. Спробуй пізніше.");
        }

        Response.Headers.CacheControl = "private, max-age=86400";
        return PhysicalFile(path, "audio/mpeg");
    }
}
