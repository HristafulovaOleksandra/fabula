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

    [Fact]
    public async Task WrongChoices_AreHiddenFromStudents_ShownInReport_AndEveryoneIsNotified()
    {
        var teacher = await api.Register("Author");
        var student = await api.Register();
        var story = await api.CreateStory(teacher);
        var scene = await api.Put($"/stories/{story.Id}/scenes/{story.StartSceneId}", new
        {
            title = "Start",
            characters = Array.Empty<object>(),
            lines = new object[] { new { speaker = "Anna", text = "The ticket office is closed, so buy a ticket on the train." } },
            choices = new object[]
            {
                new { text = "Get on the train", nextSceneId = (Guid?)story.EndSceneId, priceCrystals = 0 },
                new { text = "Wait at the ticket office", nextSceneId = (Guid?)story.EndSceneId, priceCrystals = 0, isWrong = true }
            }
        }, teacher.Token);
        Assert.Equal(HttpStatusCode.OK, scene.Status);
        Assert.False(scene.Json["choices"]![0]!["isWrong"]!.GetValue<bool>());
        Assert.True(scene.Json["choices"]![1]!["isWrong"]!.GetValue<bool>());
        var wrongId = scene.Json["choices"]![1]!["id"]!.GetValue<Guid>();
        await api.Post($"/stories/{story.Id}/publish", null, teacher.Token);

        var asStudent = await api.Get($"/stories/{story.Id}", student.Token);
        Assert.All(asStudent.Json["scenes"]!.AsArray().SelectMany(s => s!["choices"]!.AsArray()), c => Assert.False(c!["isWrong"]!.GetValue<bool>()));

        var invitation = await api.Post("/teaching/invitations", new { emailOrUsername = student.Username }, teacher.Token);
        var invited = await api.Get("/notifications", student.Token);
        Assert.Equal(1, invited.Json["unread"]!.GetValue<int>());
        Assert.Equal("Invitation", invited.Json["items"]![0]!["kind"]!.GetValue<string>());

        await api.Post($"/teaching/links/{invitation.Json["id"]!.GetValue<Guid>()}/accept", null, student.Token);
        var assignment = await api.Post("/assignments", new { studentId = student.Id, storyId = story.Id }, teacher.Token);
        var assignmentId = assignment.Json["id"]!.GetValue<Guid>();
        var studentInbox = await api.Get("/notifications", student.Token);
        Assert.Equal(2, studentInbox.Json["unread"]!.GetValue<int>());
        Assert.Equal("AssignmentGiven", studentInbox.Json["items"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal($"/stories/{story.Id}", studentInbox.Json["items"]![0]!["link"]!.GetValue<string>());

        await api.Play(student, story, wrongId);

        var teacherInbox = await api.Get("/notifications", teacher.Token);
        Assert.Equal(["AssignmentCompleted", "InvitationAccepted"], teacherInbox.Json["items"]!.AsArray().Select(n => n!["kind"]!.GetValue<string>()));
        var done = teacherInbox.Json["items"]![0]!;
        Assert.Contains("1 з 1", done["text"]!.GetValue<string>());
        Assert.Equal($"/profile?report={assignmentId}", done["link"]!.GetValue<string>());

        var report = await api.Get($"/assignments/{assignmentId}/report", teacher.Token);
        var session = report.Json["session"]!;
        Assert.Equal(1, session["understanding"]!.GetValue<int>());
        var mistake = session["mistakes"]!.AsArray().Single()!;
        Assert.Equal("Wait at the ticket office", mistake["chosen"]!.GetValue<string>());
        Assert.Equal(["Get on the train"], mistake["correct"]!.AsArray().Select(c => c!.GetValue<string>()));
        Assert.StartsWith("The ticket office is closed", mistake["prompt"]!.GetValue<string>());

        var read = await api.Post($"/notifications/{done["id"]}/read", null, teacher.Token);
        var foreign = await api.Post($"/notifications/{done["id"]}/read", null, student.Token);
        Assert.Equal(HttpStatusCode.NoContent, read.Status);
        Assert.Equal(HttpStatusCode.NotFound, foreign.Status);
        Assert.Equal(1, (await api.Get("/notifications", teacher.Token)).Json["unread"]!.GetValue<int>());
        await api.Post("/notifications/read-all", null, student.Token);
        Assert.Equal(0, (await api.Get("/notifications", student.Token)).Json["unread"]!.GetValue<int>());
    }
    [Fact]
    public async Task StudentStats_CountStoriesWordsAndQuiz_ForStudentAndTeacherOnly()
    {
        var teacher = await api.Register("Author");
        var student = await api.Register();
        var stranger = await api.Register("Author");
        var story = await PublishedStory(teacher);

        var empty = await api.Get("/stats", student.Token);
        Assert.Equal(0, empty.Json["storiesCompleted"]!.GetValue<int>());
        Assert.Null(empty.Json["averageSeconds"]);

        var words = new[] { "ticket", "office", "cafe", "platform", "train", "guard", "luggage", "timetable" };
        foreach (var word in words)
        {
            await api.Post("/words", new { word, translation = "переклад", storyId = story.Id }, student.Token);
        }

        await api.Play(student, story);
        var ticket = (await api.Get("/words", student.Token)).Json.AsArray().First(w => w!["word"]!.GetValue<string>() == "ticket")!;
        await api.Post($"/words/{ticket["id"]}/answer", new { direction = "UkrainianToEnglish", answer = "ticket" }, student.Token);
        await api.Post($"/words/{ticket["id"]}/answer", new { direction = "UkrainianToEnglish", answer = "train" }, student.Token);
        await api.Put($"/words/{ticket["id"]}/known", new { known = true }, student.Token);

        var month = await api.Get("/stats?period=month", student.Token);
        Assert.Equal(HttpStatusCode.OK, month.Status);
        Assert.Equal("Month", month.Json["period"]!.GetValue<string>());
        Assert.Equal(1, month.Json["storiesCompleted"]!.GetValue<int>());
        Assert.Equal(8, month.Json["wordsAdded"]!.GetValue<int>());
        Assert.Equal(1, month.Json["wordsLearned"]!.GetValue<int>());
        Assert.Equal(2, month.Json["quizAnswers"]!.GetValue<int>());
        Assert.Equal(1, month.Json["quizCorrect"]!.GetValue<int>());
        var row = month.Json["stories"]!.AsArray().Single()!;
        Assert.Equal(8, row["newWords"]!.GetValue<int>());
        Assert.Equal(1, row["learnedWords"]!.GetValue<int>());
        Assert.True(row["hard"]!.GetValue<bool>());

        var invitation = await api.Post("/teaching/invitations", new { emailOrUsername = student.Username }, teacher.Token);
        var beforeAccept = await api.Get($"/stats/students/{student.Id}", teacher.Token);
        await api.Post($"/teaching/links/{invitation.Json["id"]!.GetValue<Guid>()}/accept", null, student.Token);
        var asTeacher = await api.Get($"/stats/students/{student.Id}?period=all", teacher.Token);
        var asStranger = await api.Get($"/stats/students/{student.Id}", stranger.Token);
        Assert.Equal(HttpStatusCode.NotFound, beforeAccept.Status);
        Assert.Equal(HttpStatusCode.OK, asTeacher.Status);
        Assert.Equal(student.Username, asTeacher.Json["username"]!.GetValue<string>());
        Assert.Equal(8, asTeacher.Json["wordsInDictionary"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.NotFound, asStranger.Status);

        var deleted = await api.Delete("/profile", new { password = Api.Password }, student.Token);
        Assert.Equal(HttpStatusCode.NoContent, deleted.Status);
    }
}
