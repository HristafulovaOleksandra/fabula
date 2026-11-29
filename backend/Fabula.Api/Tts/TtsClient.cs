namespace Fabula.Api.Tts;

public class TtsClient(HttpClient http, ILogger<TtsClient> logger)
{
    public async Task<byte[]?> SpeakAsync(string text, string voice, double speed, CancellationToken cancellationToken)
    {
        try
        {
            var response = await http.PostAsJsonAsync("/speak", new { text, voice, speed }, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning("Сервіс озвучки недоступний: {Message}", exception.Message);
            return null;
        }
    }
}
