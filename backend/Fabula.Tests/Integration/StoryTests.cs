using System.Net;
using System.Text.Json.Nodes;

namespace Fabula.Tests.Integration;

[Collection(ApiCollection.Name)]
public class StoryTests(FabulaFactory factory)
{
    private readonly Api api = new(factory);

    private static IEnumerable<JsonNode> Lines(JsonNode story) =>
        story["scenes"]!.AsArray().SelectMany(scene => scene!["lines"]!.AsArray()).Select(line => line!);

    [Fact]
    public async Task SavingScene_StoresModelLevels()
    {
        var author = await api.Register("Author");
        var story = await api.CreateStory(author, secondLine: "This is a complicated situation for everybody.");

        var full = await api.Get($"/stories/{story.Id}", author.Token);
        var lines = Lines(full.Json).ToList();

        Assert.Equal("A2", lines.Single(l => l["text"]!.GetValue<string>().StartsWith("Excuse"))["level"]!.GetValue<string>());
        Assert.Equal("B2", lines.Single(l => l["text"]!.GetValue<string>().Contains("complicated"))["level"]!.GetValue<string>());
        Assert.Null(lines.Single(l => l["text"]!.GetValue<string>() == "Yes.")["level"]);
    }

    [Fact]
    public async Task Draft_IsHiddenUntilPublished()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await api.CreateStory(author);

        var hidden = await api.Get($"/stories/{story.Id}", student.Token);
        var publish = await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        var visible = await api.Get($"/stories/{story.Id}", student.Token);
        var library = await api.Get("/stories?level=A2", student.Token);

        Assert.Equal(HttpStatusCode.NotFound, hidden.Status);
        Assert.Equal("Published", publish.Json["status"]!.GetValue<string>());
        Assert.Equal("All", publish.Json["ageRating"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, visible.Status);
        Assert.Contains(library.Json.AsArray(), item => item!["id"]!.GetValue<Guid>() == story.Id);
    }

    [Fact]
    public async Task OtherAuthor_CannotEditStory()
    {
        var author = await api.Register("Author");
        var stranger = await api.Register("Author");
        var story = await api.CreateStory(author);

        var reply = await api.Put($"/stories/{story.Id}/scenes/{story.EndSceneId}", new
        {
            title = "Hacked",
            characters = Array.Empty<object>(),
            lines = Array.Empty<object>(),
            choices = Array.Empty<object>()
        }, stranger.Token);

        Assert.Contains(reply.Status, new[] { HttpStatusCode.NotFound, HttpStatusCode.Forbidden });
    }

    [Fact]
    public async Task ForbiddenContent_IsBlocked_ThenAppealApprovedByAdmin()
    {
        var author = await api.Register("Author");
        var admin = await api.RegisterAdmin();
        var story = await api.CreateStory(author, secondLine: $"There is {FakeMlHandler.ForbiddenWord} content here.");

        var publish = await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        var appeal = await api.Post($"/stories/{story.Id}/appeal", new { message = "This is an educational story, please check." }, author.Token);
        var queue = await api.Get("/admin/queue", admin.Token);
        var item = queue.Json.AsArray().Single(i => i!["story"]?["id"]?.GetValue<Guid>() == story.Id)!;
        var approve = await api.Post($"/admin/queue/{item["id"]!.GetValue<Guid>()}/approve", new { note = "Checked" }, admin.Token);
        var after = await api.Get($"/stories/{story.Id}", author.Token);

        Assert.Equal("Blocked", publish.Json["status"]!.GetValue<string>());
        Assert.False(string.IsNullOrEmpty(publish.Json["moderationNote"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.NoContent, appeal.Status);
        Assert.Equal("Appealed", item["status"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.NoContent, approve.Status);
        Assert.Equal("Published", after.Json["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task RudeStory_IsTwelvePlus_AndHiddenFromChildren()
    {
        var author = await api.Register("Author");
        var child = await api.Register(birthDate: DateTime.UtcNow.AddYears(-10).ToString("yyyy-MM-dd"));
        var adult = await api.Register();
        var story = await api.CreateStory(author, secondLine: $"You are such a {FakeMlHandler.RudeWord}, really.");

        var publish = await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        var forChild = await api.Get($"/stories/{story.Id}", child.Token);
        var childLibrary = await api.Get("/stories", child.Token);
        var forAdult = await api.Get($"/stories/{story.Id}", adult.Token);

        Assert.Equal("Published", publish.Json["status"]!.GetValue<string>());
        Assert.Equal("Teen", publish.Json["ageRating"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Forbidden, forChild.Status);
        Assert.DoesNotContain(childLibrary.Json.AsArray(), i => i!["id"]!.GetValue<Guid>() == story.Id);
        Assert.Equal(HttpStatusCode.OK, forAdult.Status);
    }

    [Fact]
    public async Task PrivateStory_IsNotInLibrary()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await api.CreateStory(author);
        var current = await api.Get($"/stories/{story.Id}", author.Token);

        var update = await api.Put($"/stories/{story.Id}", new
        {
            title = current.Json["title"]!.GetValue<string>(),
            level = "A2",
            priceCrystals = 0,
            tagIds = new[] { 1 },
            words = new[] { new { word = "ticket", translation = "квиток" } },
            visibility = "Private"
        }, author.Token);
        await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        var library = await api.Get("/stories", student.Token);
        var direct = await api.Get($"/stories/{story.Id}", student.Token);

        Assert.Equal(HttpStatusCode.OK, update.Status);
        Assert.DoesNotContain(library.Json.AsArray(), i => i!["id"]!.GetValue<Guid>() == story.Id);
        Assert.NotEqual(HttpStatusCode.OK, direct.Status);
    }
}
