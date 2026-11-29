using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Fabula.Api.Storage;

namespace Fabula.Api.Tts;

public class TtsCache(ImageStorage storage, TtsClient client)
{
    private const string Folder = "tts";
    private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> inFlight = new();

    public static string Normalize(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string Key(string text, string voice, double speed) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{voice}|{speed.ToString("0.00", CultureInfo.InvariantCulture)}|{text}")))[..32];

    public async Task<string?> GetAsync(string text, string voice, double speed, CancellationToken cancellationToken)
    {
        var directory = Directory.CreateDirectory(Path.Combine(storage.RootPath, Folder));
        var path = Path.Combine(directory.FullName, $"{Key(text, voice, speed)}.mp3");
        if (File.Exists(path))
        {
            return path;
        }

        var job = inFlight.GetOrAdd(path, _ => new Lazy<Task<string?>>(() => GenerateAsync(path, text, voice, speed)));
        return await job.Value.WaitAsync(cancellationToken);
    }

    private async Task<string?> GenerateAsync(string path, string text, string voice, double speed)
    {
        await Task.Yield();
        try
        {
            var audio = await client.SpeakAsync(text, voice, speed, CancellationToken.None);
            if (audio is null)
            {
                return null;
            }

            var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllBytesAsync(temporary, audio);
            File.Move(temporary, path, overwrite: true);
            return path;
        }
        finally
        {
            inFlight.TryRemove(path, out _);
        }
    }
}
