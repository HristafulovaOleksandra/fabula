using System.Threading.Channels;
using Fabula.Api.Entities;

namespace Fabula.Api.Tts;

public record SpeechItem(string Text, string Voice);

public static class StorySpeech
{
    public static string NarratorVoice(Story story) => story.NarratorVoice ?? Voices.Narrator;

    public static string VoiceFor(Story story, string? speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker))
        {
            return NarratorVoice(story);
        }

        var character = story.Cast.FirstOrDefault(c => c.Name == speaker.Trim());
        return character is null ? Voices.Words : character.Voice ?? Voices.Auto(character.Order);
    }

    public static IReadOnlyList<SpeechItem> Items(Story story, IEnumerable<Scene> scenes) =>
        scenes.SelectMany(scene => scene.Lines.OrderBy(l => l.Order))
            .Where(line => line.Kind == LineKind.Speech)
            .Select(line => new SpeechItem(TtsCache.Normalize(line.Text), VoiceFor(story, line.Speaker)))
            .Where(item => item.Text.Length > 0 && item.Text.Length <= Voices.MaxTextLength)
            .Distinct()
            .ToList();

    public static IReadOnlyList<Scene> PlayOrder(Story story)
    {
        var byId = story.Scenes.ToDictionary(s => s.Id);
        var ordered = new List<Scene>();
        var seen = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        if (story.StartSceneId is { } start)
        {
            queue.Enqueue(start);
        }

        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!seen.Add(id) || !byId.TryGetValue(id, out var scene))
            {
                continue;
            }

            ordered.Add(scene);
            foreach (var next in scene.Choices.OrderBy(c => c.Order).Select(c => c.NextSceneId).OfType<Guid>())
            {
                queue.Enqueue(next);
            }
        }

        return ordered;
    }
}

public class TtsWarmupQueue
{
    private readonly Channel<SpeechItem> channel = Channel.CreateBounded<SpeechItem>(
        new BoundedChannelOptions(5000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public ChannelReader<SpeechItem> Reader => channel.Reader;

    public void Enqueue(IEnumerable<SpeechItem> items)
    {
        foreach (var item in items)
        {
            channel.Writer.TryWrite(item);
        }
    }
}

public class TtsWarmupService(TtsWarmupQueue queue, TtsCache cache, ILogger<TtsWarmupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await cache.GetAsync(item.Text, item.Voice, 1, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Speech warmup failed");
            }
        }
    }
}
