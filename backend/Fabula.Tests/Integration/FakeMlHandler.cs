using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fabula.Tests.Integration;

public class FakeMlHandler : HttpMessageHandler
{
    public const string ForbiddenWord = "forbiddenword";
    public const string RudeWord = "rudeword";
    public const string HardWord = "complicated";
    public const string UnsafeImageMarker = "UNSAFE-IMAGE";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        JsonNode response = path switch
        {
            "/health" => new JsonObject { ["status"] = "ok", ["model"] = "fake-model" },
            "/calibration" => new JsonObject(),
            "/grammar" => new JsonObject { ["model"] = "fake-grammar", ["tags"] = new JsonArray("questions", "future_will"), ["baseRates"] = new JsonObject { ["questions"] = 0.3, ["future_will"] = 0.08 } },
            "/moderate/image" => body!.Contains(UnsafeImageMarker) ? Moderation("16+", "review") : Moderation("6+", "ok"),
            "/moderate/texts" => new JsonObject { ["results"] = new JsonArray(Texts(body).Select(text => (JsonNode)ModerateText(text)).ToArray()) },
            "/analyze" => new JsonObject
            {
                ["model"] = "fake-model",
                ["results"] = new JsonArray(Texts(body).Select(text => (JsonNode)Analyze(text, KnownWords(body))).ToArray())
            },
            _ => throw new InvalidOperationException($"Невідомий запит до ML-сервісу: {path}")
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(response.ToJsonString(), Encoding.UTF8, "application/json")
        };
    }

    private static IEnumerable<string> Texts(string? body) =>
        JsonNode.Parse(body ?? "{}")?["texts"]?.AsArray().Select(node => node!.GetValue<string>()) ?? [];

    private static HashSet<string> KnownWords(string? body) =>
        (JsonNode.Parse(body ?? "{}")?["knownWords"]?.AsArray().Select(node => node!.GetValue<string>().ToLowerInvariant()) ?? []).ToHashSet();

    private static JsonObject Moderation(string age, string verdict) => new()
    {
        ["age"] = age,
        ["verdict"] = verdict,
        ["reasons"] = new JsonArray(),
        ["words"] = new JsonArray()
    };

    private static JsonObject ModerateText(string text)
    {
        var lower = text.ToLowerInvariant();
        if (lower.Contains(ForbiddenWord))
        {
            var result = Moderation("16+", "blocked");
            result["reasons"] = new JsonArray("sexual");
            var start = lower.IndexOf(ForbiddenWord, StringComparison.Ordinal);
            result["words"] = new JsonArray(new JsonObject
            {
                ["text"] = text.Substring(start, ForbiddenWord.Length),
                ["start"] = start,
                ["end"] = start + ForbiddenWord.Length,
                ["kind"] = "sexual"
            });
            return result;
        }

        return lower.Contains(RudeWord) ? Moderation("12+", "ok") : Moderation("6+", "ok");
    }

    private static IEnumerable<string> Grammar(string text)
    {
        if (text.Contains('?'))
        {
            yield return "questions";
        }

        if (text.Contains(" will ", StringComparison.OrdinalIgnoreCase))
        {
            yield return "future_will";
        }
    }

    private static JsonObject Analyze(string text, HashSet<string> known)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        var tooShort = words < 3;
        var hard = text.Contains(HardWord, StringComparison.OrdinalIgnoreCase) && !known.Contains(HardWord);
        return new JsonObject
        {
            ["moderation"] = ModerateText(text),
            ["level"] = tooShort ? null : hard ? "B2" : "A2",
            ["score"] = tooShort ? null : hard ? 3.2 : 1.1,
            ["confidence"] = tooShort ? null : 0.9,
            ["scale"] = "dialogue",
            ["tooShort"] = tooShort,
            ["sentences"] = new JsonArray(),
            ["words"] = new JsonArray(),
            ["grammar"] = new JsonArray(Grammar(text).Select(tag => (JsonNode)new JsonObject
            {
                ["tag"] = tag,
                ["probability"] = 0.95,
                ["spans"] = new JsonArray()
            }).ToArray())
        };
    }
}
