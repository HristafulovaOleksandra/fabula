using System.Net;
using System.Text.Json.Nodes;
using Fabula.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fabula.Tests.Integration;

[Collection(ApiCollection.Name)]
public class EconomyFlowTests(FabulaFactory factory)
{
    private readonly Api api = new(factory);

    private async Task<PublishedStory> PublishedStory(Account author)
    {
        var story = await api.CreateStory(author);
        var publish = await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        Assert.Equal("Published", publish.Json["status"]!.GetValue<string>());
        return story;
    }

    private async Task Update(Func<FabulaDbContext, Task> change)
    {
        using var scope = factory.Services.CreateScope();
        await change(scope.ServiceProvider.GetRequiredService<FabulaDbContext>());
    }

    private async Task<int> Balance(Account account) =>
        (await api.Get("/wallet", account.Token)).Json["balance"]!.GetValue<int>();

    private static List<(string Reason, int Amount)> Rewards(JsonNode summary) =>
        summary["rewards"]!.AsArray().Select(r => (r!["reason"]!.GetValue<string>(), r["amount"]!.GetValue<int>())).ToList();

    [Fact]
    public async Task Author_EarnsShareOfSale_AndCrystalPerNewReader()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await PublishedStory(author);
        await Update(db => db.Stories.Where(s => s.Id == story.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PriceCrystals, 60)));
        await Update(db => db.Users.Where(u => u.Id == student.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.CrystalBalance, 100)));

        var purchase = await api.Post($"/play/{story.Id}/purchase", null, student.Token);
        await api.Play(student, story);
        await api.Play(student, story);

        Assert.Equal(HttpStatusCode.OK, purchase.Status);
        Assert.Equal(50 + 42 + 1, await Balance(author));
    }

    [Fact]
    public async Task StoryRewards_AreCappedPerDay_AndThreeStoriesGiveWeeklyGoal()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var summaries = new List<JsonNode>();
        for (var index = 0; index < 5; index++)
        {
            summaries.Add(await api.Play(student, await PublishedStory(author)));
        }

        var storyRewards = summaries.Select(s => Rewards(s).Single(r => r.Reason == "StoryCompleted").Amount).ToList();
        var completed = await api.Get("/play/completed", student.Token);
        var wallet = await api.Get("/wallet", student.Token);

        Assert.Equal([12, 12, 12, 4, 0], storyRewards);
        Assert.Contains(("WeeklyGoal", 15), Rewards(summaries[2]));
        Assert.DoesNotContain(Rewards(summaries[3]), r => r.Reason == "WeeklyGoal");
        Assert.Equal(5, completed.Json.AsArray().Count);
        Assert.True(wallet.Json["weeklyGoal"]!["rewarded"]!.GetValue<bool>());
        Assert.Equal(50 + 40 + 5 + 15, wallet.Json["balance"]!.GetValue<int>());
    }

    [Fact]
    public async Task QuizHint_RemovesTwoWrongOptions_AndFiveAnswersCompleteDailyGoal()
    {
        var student = await api.Register();
        var saved = await api.Post("/words", new { word = "ticket", translation = "квиток" }, student.Token);
        var wordId = saved.Json["id"]!.GetValue<Guid>();
        string[] options = ["потяг", "квиток", "вокзал", "сумка"];

        var hint = await api.Post($"/words/{wordId}/hint", new { direction = "EnglishToUkrainian", options }, student.Token);
        var rewards = new List<int>();
        for (var index = 0; index < 5; index++)
        {
            var answer = await api.Post($"/words/{wordId}/answer", new { direction = "EnglishToUkrainian", answer = "квиток" }, student.Token);
            rewards.Add(answer.Json["rewards"]!.AsArray().Count);
        }

        await Update(db => db.Users.Where(u => u.Id == student.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.CrystalBalance, 2)));
        var poor = await api.Post($"/words/{wordId}/hint", new { direction = "EnglishToUkrainian", options }, student.Token);

        var removed = hint.Json["removed"]!.AsArray().Select(o => o!.GetValue<string>()).ToList();
        Assert.Equal(2, removed.Count);
        Assert.DoesNotContain("квиток", removed);
        Assert.Equal(45, hint.Json["balance"]!.GetValue<int>());
        Assert.Equal([0, 0, 0, 0, 1], rewards);
        Assert.Equal(HttpStatusCode.Conflict, poor.Status);
    }

    [Fact]
    public async Task Promotion_ChargesAuthor_ShowsStoryInLibrary_AndCannotRepeat()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await PublishedStory(author);
        var draft = await api.CreateStory(author);

        var promoted = await api.Post($"/stories/{story.Id}/promotion", null, author.Token);
        var again = await api.Post($"/stories/{story.Id}/promotion", null, author.Token);
        var draftPromotion = await api.Post($"/stories/{draft.Id}/promotion", null, author.Token);
        var library = await api.Get("/promotions", student.Token);
        var foreign = await api.Post($"/stories/{story.Id}/promotion", null, student.Token);
        var mine = await api.Get("/promotions/mine", author.Token);

        Assert.Equal(HttpStatusCode.OK, promoted.Status);
        Assert.True(promoted.Json["active"]!.GetValue<bool>());
        Assert.Equal(0, await Balance(author));
        Assert.Equal(HttpStatusCode.Conflict, again.Status);
        Assert.Equal(HttpStatusCode.Conflict, draftPromotion.Status);
        Assert.Contains(library.Json.AsArray(), s => s!["id"]!.GetValue<Guid>() == story.Id);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.Status);
        Assert.Equal(0, mine.Json["balance"]!.GetValue<int>());
        Assert.Contains(mine.Json["active"]!.AsArray(), p => p!["storyId"]!.GetValue<Guid>() == story.Id);
        Assert.DoesNotContain(mine.Json["active"]!.AsArray(), p => p!["storyId"]!.GetValue<Guid>() == draft.Id);
    }
}
