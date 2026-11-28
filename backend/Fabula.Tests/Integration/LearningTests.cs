using System.Net;
using Fabula.Api.Placement;
using Microsoft.Extensions.DependencyInjection;

namespace Fabula.Tests.Integration;

[Collection(ApiCollection.Name)]
public class LearningTests(FabulaFactory factory)
{
    private readonly Api api = new(factory);

    private async Task<PublishedStory> PublishedStory(Account author)
    {
        var story = await api.CreateStory(author);
        var publish = await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        Assert.Equal("Published", publish.Json["status"]!.GetValue<string>());
        return story;
    }

    [Fact]
    public async Task FinishingStory_RewardsOnlyTheFirstTime()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await PublishedStory(author);

        var first = await api.Play(student, story);
        var second = await api.Play(student, story);
        var completed = await api.Get("/play/completed", student.Token);

        Assert.True(first["completed"]!.GetValue<bool>());
        var rewards = first["rewards"]!.AsArray().Select(r => (r!["reason"]!.GetValue<string>(), r["amount"]!.GetValue<int>())).ToList();
        Assert.Contains(("StoryCompleted", 12), rewards);
        Assert.Contains(("DailyGoal", 5), rewards);
        Assert.Equal(67, first["balance"]!.GetValue<int>());
        Assert.Empty(second["rewards"]!.AsArray());
        Assert.Contains(completed.Json.AsArray(), id => id!.GetValue<Guid>() == story.Id);
    }

    [Fact]
    public async Task StudentWhoRatedStory_CanDeleteAccount_AndRatingIsRemoved()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await PublishedStory(author);
        await api.Play(student, story);

        var rate = await api.Put($"/stories/{story.Id}/rating", new { stars = 4 }, student.Token);
        Assert.Equal(1, rate.Json["ratingCount"]!.GetValue<int>());

        var delete = await api.Delete("/profile", new { password = Api.Password }, student.Token);
        var afterDelete = await api.Get($"/stories/{story.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.Status);
        Assert.Equal(0, afterDelete.Json["ratingCount"]!.GetValue<int>());
    }

    [Fact]
    public async Task PaidChoice_IsChargedOnce()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await PublishedStory(author);

        await api.Play(student, story, story.PaidChoiceId);
        var afterFirst = (await api.Get("/wallet", student.Token)).Json["balance"]!.GetValue<int>();
        await api.Play(student, story, story.PaidChoiceId);
        var afterSecond = (await api.Get("/wallet", student.Token)).Json["balance"]!.GetValue<int>();

        Assert.Equal(50 - 10 + 12 + 5, afterFirst);
        Assert.Equal(afterFirst, afterSecond);
    }

    [Fact]
    public async Task Author_PlayingOwnStory_GetsNothing()
    {
        var author = await api.Register("Author");
        var story = await PublishedStory(author);

        var summary = await api.Play(author, story, story.PaidChoiceId);
        var wallet = await api.Get("/wallet", author.Token);

        Assert.Empty(summary["rewards"]!.AsArray());
        Assert.Equal(50, wallet.Json["balance"]!.GetValue<int>());
    }

    [Fact]
    public async Task PlacementTest_AllCorrect_GivesC_AndIncompleteIsRejected()
    {
        var student = await api.Register();
        var bank = factory.Services.GetRequiredService<PlacementTest>();

        var drawn = await api.Get("/placement", student.Token);
        var questions = drawn.Json["questions"]!.AsArray().Select(q => q!["id"]!.GetValue<int>()).ToList();
        var incomplete = await api.Post("/placement", new { answers = new[] { new { questionId = questions[0], choice = 0 } } }, student.Token);
        var answers = questions.Select(id => new { questionId = id, choice = bank.Questions.Single(q => q.Id == id).Correct }).ToArray();
        var result = await api.Post("/placement", new { answers }, student.Token);

        Assert.Equal(8, questions.Count);
        Assert.DoesNotContain("correct", drawn.Json.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.Status);
        Assert.Equal("C", result.Json["level"]!.GetValue<string>());
        Assert.Equal("C", result.Json["user"]!["level"]!.GetValue<string>());
    }

    [Fact]
    public async Task Word_IsLearnedAfterThreeCorrectAnswersInARow()
    {
        var student = await api.Register();
        var saved = await api.Post("/words", new { word = "ticket", translation = "квиток" }, student.Token);
        var wordId = saved.Json["id"]!.GetValue<Guid>();

        var answers = new List<bool>();
        foreach (var (direction, answer) in new[]
                 {
                     ("EnglishToUkrainian", "квиток"), ("EnglishToUkrainian", "квиток"), ("UkrainianToEnglish", "train"),
                     ("UkrainianToEnglish", "Ticket"), ("EnglishToUkrainian", "квиток"), ("EnglishToUkrainian", "квиток")
                 })
        {
            var reply = await api.Post($"/words/{wordId}/answer", new { direction, answer }, student.Token);
            answers.Add(reply.Json["learned"]!.GetValue<bool>());
        }

        Assert.Equal([false, false, false, false, false, true], answers);
    }

    [Fact]
    public async Task Homework_IsDoneAfterFinish_AndReportIsTeacherOnly()
    {
        var teacher = await api.Register("Author");
        var student = await api.Register();
        var stranger = await api.Register("Author");
        var story = await PublishedStory(teacher);

        var invitation = await api.Post("/teaching/invitations", new { emailOrUsername = student.Username }, teacher.Token);
        await api.Post($"/teaching/links/{invitation.Json["id"]!.GetValue<Guid>()}/accept", null, student.Token);
        var assignment = await api.Post("/assignments", new { studentId = student.Id, storyId = story.Id, note = "Read it" }, teacher.Token);
        var strangerAssign = await api.Post("/assignments", new { studentId = student.Id, storyId = story.Id }, stranger.Token);
        await api.Post("/words", new { word = "ticket", translation = "квиток", storyId = story.Id }, student.Token);
        await api.Play(student, story);
        var given = await api.Get("/assignments/given", teacher.Token);
        var assignmentId = assignment.Json["id"]!.GetValue<Guid>();
        var report = await api.Get($"/assignments/{assignmentId}/report", teacher.Token);
        var forStudent = await api.Get($"/assignments/{assignmentId}/report", student.Token);
        var forStranger = await api.Get($"/assignments/{assignmentId}/report", stranger.Token);

        Assert.Equal(HttpStatusCode.OK, assignment.Status);
        Assert.Equal(HttpStatusCode.BadRequest, strangerAssign.Status);
        Assert.Equal("Done", given.Json[0]!["state"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, report.Status);
        Assert.Equal(["Start", "End"], report.Json["session"]!["scenes"]!.AsArray().Select(s => s!.GetValue<string>()));
        Assert.Equal("End", report.Json["session"]!["ending"]!.GetValue<string>());
        Assert.Equal(1, report.Json["targetWordsAdded"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.Forbidden, forStudent.Status);
        Assert.Equal(HttpStatusCode.NotFound, forStranger.Status);
    }
}
