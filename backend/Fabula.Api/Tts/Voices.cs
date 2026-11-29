namespace Fabula.Api.Tts;

public record VoiceDto(string Id, string Name, bool Female, bool British);

public static class Voices
{
    public const string Narrator = "bf_emma";
    public const string Words = "af_heart";
    public const double SlowSpeed = 0.7;
    public const int MaxTextLength = 1200;

    public static readonly IReadOnlyList<VoiceDto> Characters =
    [
        new("af_heart", "Heart", true, false),
        new("am_michael", "Michael", false, false),
        new("af_bella", "Bella", true, false),
        new("bm_george", "George", false, true),
        new("bf_isabella", "Isabella", true, true),
        new("am_fenrir", "Fenrir", false, false),
        new("af_nicole", "Nicole", true, false),
        new("bm_fable", "Fable", false, true),
        new("bf_emma", "Emma", true, true),
        new("am_puck", "Puck", false, false)
    ];

    public static bool IsCharacterVoice(string? voice) => voice is not null && Characters.Any(v => v.Id == voice);

    public static bool IsKnown(string voice) => IsCharacterVoice(voice) || voice == Narrator || voice == Words;

    public static string Auto(int order) => Characters[((order % Characters.Count) + Characters.Count) % Characters.Count].Id;
}
