using System.Net;
using System.Text.Json.Nodes;
using Fabula.Api.Placement;
using Microsoft.Extensions.DependencyInjection;

namespace Fabula.Tests.Integration;

[Collection(ApiCollection.Name)]
public class AdminReviewTests(FabulaFactory factory)
{
    private readonly Api api = new(factory);

    private static string ForbiddenLine => $"There is {FakeMlHandler.ForbiddenWord} content here.";

    private async Task<(Account Admin, PublishedStory Story, Guid ItemId)> AppealedStoryAsync(Account author)
    {
        var admin = await api.RegisterAdmin();
        var story = await api.CreateStory(author, secondLine: ForbiddenLine);
        await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        await api.Post($"/stories/{story.Id}/appeal", new { message = "Please check." }, author.Token);
        var queue = await api.Get("/admin/queue", admin.Token);
        var item = queue.Json.AsArray().Single(i => i!["story"]?["id"]?.GetValue<Guid>() == story.Id)!;
        return (admin, story, item["id"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Admin_SetsAgeForOnePlace()
    {
        var author = await api.Register("Author");
        var (admin, story, itemId) = await AppealedStoryAsync(author);

        var decide = await api.Post($"/admin/queue/{itemId}/decide", new
        {
            block = false,
            items = new[] { new { content = ForbiddenLine, age = "Teen", blocked = false } }
        }, admin.Token);
        var after = await api.Get($"/stories/{story.Id}", author.Token);
        var report = await api.Post($"/stories/{story.Id}/moderation", null, author.Token);
        var finding = report.Json["findings"]!.AsArray().Single(f => f!["text"]?.GetValue<string>() == ForbiddenLine)!;

        Assert.Equal(HttpStatusCode.NoContent, decide.Status);
        Assert.Equal("Published", after.Json["status"]!.GetValue<string>());
        Assert.Equal("Teen", after.Json["ageRating"]!.GetValue<string>());
        Assert.True(finding["decided"]!.GetValue<bool>());
        Assert.Equal("Mature", finding["modelAge"]!.GetValue<string>());
        Assert.Equal("Teen", finding["age"]!.GetValue<string>());
    }

    [Fact]
    public async Task Admin_SetsAgeForWholeStory()
    {
        var author = await api.Register("Author");
        var (admin, story, itemId) = await AppealedStoryAsync(author);

        var decide = await api.Post($"/admin/queue/{itemId}/decide", new { block = false, storyAge = "All" }, admin.Token);
        var after = await api.Get($"/stories/{story.Id}", author.Token);
        var history = await api.Get("/admin/queue?history=true", admin.Token);
        var resolved = history.Json.AsArray().Single(i => i!["id"]!.GetValue<Guid>() == itemId)!;

        Assert.Equal(HttpStatusCode.NoContent, decide.Status);
        Assert.Equal("All", after.Json["ageRating"]!.GetValue<string>());
        Assert.Contains("6+", resolved["resolutionNote"]!.GetValue<string>());
    }

    [Fact]
    public async Task Admin_BlocksOnePlace_StoryIsBlocked()
    {
        var author = await api.Register("Author");
        var (admin, story, itemId) = await AppealedStoryAsync(author);

        var decide = await api.Post($"/admin/queue/{itemId}/decide", new
        {
            block = false,
            items = new[] { new { content = ForbiddenLine, age = "Mature", blocked = true } }
        }, admin.Token);
        var after = await api.Get($"/stories/{story.Id}", author.Token);
        var republish = await api.Post($"/stories/{story.Id}/publish", null, author.Token);

        Assert.Equal(HttpStatusCode.NoContent, decide.Status);
        Assert.Equal("Blocked", after.Json["status"]!.GetValue<string>());
        Assert.Contains("Сцена", after.Json["moderationNote"]!.GetValue<string>());
        Assert.Equal("Blocked", republish.Json["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task AuthorWithRejectedStories_IsMarkedInUserList()
    {
        var author = await api.Register("Author");
        var (admin, _, itemId) = await AppealedStoryAsync(author);
        await api.Post($"/admin/queue/{itemId}/reject", new { note = "No" }, admin.Token);

        var users = await api.Get($"/admin/users?q={author.Username}&sort=risk", admin.Token);
        var row = users.Json.AsArray().Single(u => u!["username"]!.GetValue<string>() == author.Username)!;

        Assert.Equal("Warning", row["trust"]!["level"]!.GetValue<string>());
        Assert.Equal(1, row["trust"]!["rejected"]!.GetValue<int>());
    }

    [Fact]
    public async Task Admin_LabelsLineLevel_AndExportsIt()
    {
        var author = await api.Register("Author");
        var admin = await api.RegisterAdmin();
        var story = await api.CreateStory(author, secondLine: "This is a complicated situation for everybody.");
        var detail = await api.Get($"/admin/ml-stats/stories/{story.Id}", admin.Token);
        var line = detail.Json["lines"]!.AsArray().First(l => l!["level"] is not null)!;
        var lineId = line["id"]!.GetValue<Guid>();

        var forbidden = await api.Put($"/admin/ml-stats/lines/{lineId}/level", new { level = "A1" }, author.Token);
        var label = await api.Put($"/admin/ml-stats/lines/{lineId}/level", new { level = "A1" }, admin.Token);
        var training = await api.Get("/admin/ml-stats/training", admin.Token);
        var labeled = await api.Get($"/admin/ml-stats/stories/{story.Id}", admin.Token);
        var export = await factory.CreateClient().SendAsync(new HttpRequestMessage(HttpMethod.Get, "/api/admin/ml-stats/export/levels.csv")
        {
            Headers = { Authorization = new("Bearer", admin.Token) }
        });
        var csv = await export.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.Status);
        Assert.Equal(HttpStatusCode.NoContent, label.Status);
        Assert.True(training.Json["feedback"]!["labeled"]!.GetValue<int>() >= 1);
        Assert.Equal("A1", labeled.Json["lines"]!.AsArray().Single(l => l!["id"]!.GetValue<Guid>() == lineId)!["correctLevel"]!.GetValue<string>());
        Assert.Contains(line["text"]!.GetValue<string>(), csv);
    }

    [Fact]
    public async Task Student_IsOfferedRetest_AfterEnoughStories()
    {
        var settings = factory.Services.GetRequiredService<LearningSettings>();
        var bank = factory.Services.GetRequiredService<PlacementTest>();
        var author = await api.Register("Author");
        var student = await api.Register();

        async Task<JsonNode> TakeTest()
        {
            var drawn = await api.Get("/placement", student.Token);
            var answers = drawn.Json["questions"]!.AsArray()
                .Select(q => q!["id"]!.GetValue<int>())
                .Select(id => new { questionId = id, choice = bank.Questions.Single(q => q.Id == id).Correct })
                .ToArray();
            return (await api.Post("/placement", new { answers }, student.Token)).Json;
        }

        await TakeTest();
        for (var index = 0; index < settings.RetestAfterStories; index++)
        {
            var story = await api.CreateStory(author);
            await api.Post($"/stories/{story.Id}/publish", null, author.Token);
            await api.Play(student, story);
        }

        var due = await api.Get("/placement/status", student.Token);
        var notifications = await api.Get("/notifications", student.Token);
        var retest = await TakeTest();
        var after = await api.Get("/placement/status", student.Token);

        Assert.True(due.Json["due"]!.GetValue<bool>());
        Assert.Equal(settings.RetestAfterStories, due.Json["storiesSince"]!.GetValue<int>());
        Assert.Contains("LevelCheck", notifications.Json.ToJsonString());
        Assert.Equal("C", retest["previousLevel"]!.GetValue<string>());
        Assert.False(after.Json["due"]!.GetValue<bool>());
        Assert.Equal(0, after.Json["storiesSince"]!.GetValue<int>());
        Assert.Equal(2, after.Json["history"]!.AsArray().Count);
    }
}
