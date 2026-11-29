using System.Net;
using System.Net.Http.Headers;

namespace Fabula.Tests.Integration;

[Collection(ApiCollection.Name)]
public class TtsTests(FabulaFactory factory)
{
    private readonly Api api = new(factory);
    private readonly HttpClient client = factory.CreateClient();

    private async Task<HttpResponseMessage> Speak(string query, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tts?" + query);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Speech_IsGeneratedOnce_ThenServedFromCache()
    {
        var student = await api.Register();
        var text = $"Where is the station {Guid.NewGuid():N}?";

        var anonymous = await Speak($"text={Uri.EscapeDataString(text)}", null);
        var before = FakeTtsHandler.Calls;
        var first = await Speak($"text={Uri.EscapeDataString(text)}&voice=am_michael", student.Token);
        var second = await Speak($"text={Uri.EscapeDataString("  " + text.Replace(" ", "   "))}&voice=am_michael", student.Token);
        var slow = await Speak($"text={Uri.EscapeDataString(text)}&voice=am_michael&slow=true", student.Token);
        var unknownVoice = await Speak($"text=hello&voice=robot", student.Token);
        var empty = await Speak("text=%20&voice=af_heart", student.Token);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("audio/mpeg", first.Content.Headers.ContentType?.MediaType);
        Assert.Equal(await first.Content.ReadAsByteArrayAsync(), await second.Content.ReadAsByteArrayAsync());
        Assert.Contains("0.7", await slow.Content.ReadAsStringAsync());
        Assert.Equal(before + 2, FakeTtsHandler.Calls);
        Assert.Equal(HttpStatusCode.BadRequest, unknownVoice.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task Character_GetsAutomaticVoice_AndAuthorCanChangeIt()
    {
        var author = await api.Register("Author");
        var story = await api.CreateStory(author);
        var voices = (await api.Get("/tts/voices", author.Token)).Json;

        var created = await api.Post($"/stories/{story.Id}/characters", new { name = "Anna", states = Array.Empty<object>() }, author.Token);
        var id = created.Json["id"]!.GetValue<Guid>();
        var changed = await api.Put($"/stories/{story.Id}/characters/{id}", new { name = "Anna", states = Array.Empty<object>(), voice = "bm_george" }, author.Token);
        var renamed = await api.Put($"/stories/{story.Id}/characters/{id}", new { name = "Anne", states = Array.Empty<object>() }, author.Token);
        var invalid = await api.Put($"/stories/{story.Id}/characters/{id}", new { name = "Anne", states = Array.Empty<object>(), voice = "robot" }, author.Token);

        Assert.Equal(10, voices["characters"]!.AsArray().Count);
        Assert.Equal("bf_emma", voices["narrator"]!.GetValue<string>());
        Assert.Contains(created.Json["voice"]!.GetValue<string>(), voices["characters"]!.AsArray().Select(v => v!["id"]!.GetValue<string>()));
        Assert.Equal("bm_george", changed.Json["voice"]!.GetValue<string>());
        Assert.Equal("bm_george", renamed.Json["voice"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.BadRequest, invalid.Status);
    }

    [Fact]
    public async Task Author_ChoosesNarratorVoice()
    {
        var author = await api.Register("Author");
        var other = await api.Register("Author");
        var story = await api.CreateStory(author);

        var before = (await api.Get($"/stories/{story.Id}", author.Token)).Json;
        var changed = await api.Put($"/stories/{story.Id}/narrator-voice", new { voice = "am_fenrir" }, author.Token);
        var invalid = await api.Put($"/stories/{story.Id}/narrator-voice", new { voice = "robot" }, author.Token);
        var stranger = await api.Put($"/stories/{story.Id}/narrator-voice", new { voice = "af_bella" }, other.Token);
        var after = (await api.Get($"/stories/{story.Id}", author.Token)).Json;

        Assert.Equal("bf_emma", before["narratorVoice"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.Status);
        Assert.Equal(HttpStatusCode.NotFound, stranger.Status);
        Assert.Equal("am_fenrir", after["narratorVoice"]!.GetValue<string>());
    }

    [Fact]
    public async Task Admin_HasNoDictionary()
    {
        var admin = await api.RegisterAdmin();

        var word = await api.Post("/words", new { word = "ticket", translation = "квиток" }, admin.Token);
        var rule = await api.Post("/rules", new { title = "Past Simple", text = "Use it for finished actions." }, admin.Token);

        Assert.Equal(HttpStatusCode.Forbidden, word.Status);
        Assert.Equal(HttpStatusCode.Forbidden, rule.Status);
    }
}
