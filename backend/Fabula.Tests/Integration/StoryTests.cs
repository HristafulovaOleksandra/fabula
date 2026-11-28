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
    public async Task KeptAndTargetWords_DoNotRaiseTheLevel_AndChangesRerateLines()
    {
        var author = await api.Register("Author");
        var story = await api.CreateStory(author, secondLine: "This is a complicated situation for everybody.");
        string HardLineLevel(JsonNode full) =>
            Lines(full).Single(l => l["text"]!.GetValue<string>().Contains("complicated"))["level"]!.GetValue<string>();
        async Task<JsonNode> Rerated()
        {
            var full = await api.Get($"/stories/{story.Id}", author.Token);
            Assert.Contains(Lines(full.Json), l => l["kind"]!.GetValue<string>() == "Speech" && !l["levelChecked"]!.GetValue<bool>());
            var rated = await api.Post($"/stories/{story.Id}/rate-lines", null, author.Token);
            Assert.Equal(0, rated.Json["pending"]!.GetValue<int>());
            return (await api.Get($"/stories/{story.Id}", author.Token)).Json;
        }

        Assert.Equal("B2", HardLineLevel((await api.Get($"/stories/{story.Id}", author.Token)).Json));

        await api.Post($"/stories/{story.Id}/allowed-words", new { word = "Complicated" }, author.Token);
        Assert.Equal("A2", HardLineLevel(await Rerated()));

        await api.Delete($"/stories/{story.Id}/allowed-words/complicated", token: author.Token);
        Assert.Equal("B2", HardLineLevel(await Rerated()));

        var update = await api.Put($"/stories/{story.Id}", new
        {
            title = "Test story",
            description = "Integration test",
            level = "A2",
            priceCrystals = 0,
            tagIds = new[] { 1 },
            words = new[] { new { word = "ticket", translation = "квиток" }, new { word = "complicated", translation = "складний" } }
        }, author.Token);
        Assert.Equal(HttpStatusCode.OK, update.Status);
        Assert.Equal("A2", HardLineLevel(await Rerated()));

        var sameWords = await api.Put($"/stories/{story.Id}", new
        {
            title = "Renamed story",
            description = "Integration test",
            level = "A2",
            priceCrystals = 0,
            tagIds = new[] { 1 },
            words = new[] { new { word = "Ticket", translation = "квиток" }, new { word = "complicated", translation = "складний" } }
        }, author.Token);
        Assert.All(Lines(sameWords.Json).Where(l => l["kind"]!.GetValue<string>() == "Speech"), l => Assert.True(l["levelChecked"]!.GetValue<bool>()));
    }

    [Fact]
    public async Task SavingScene_StoresGrammarTags_AndKeepsThemForUnchangedText()
    {
        var author = await api.Register("Author");
        var story = await api.CreateStory(author, firstLine: "Excuse me, I need a ticket.", secondLine: "Will you show me your ticket?");

        var full = await api.Get($"/stories/{story.Id}", author.Token);
        var guard = Lines(full.Json).Single(l => l["text"]!.GetValue<string>().StartsWith("Will"));
        var anna = Lines(full.Json).Single(l => l["text"]!.GetValue<string>().StartsWith("Excuse"));

        Assert.Equal(["questions"], guard["grammarTags"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Empty(anna["grammarTags"]!.AsArray());

        var resave = await api.Put($"/stories/{story.Id}/scenes/{story.EndSceneId}", new
        {
            title = "End",
            characters = Array.Empty<object>(),
            lines = new object[] { new { id = guard["id"]!.GetValue<Guid>(), speaker = "Guard", text = "Will you show me your ticket?" }, new { speaker = "Guard", text = "I will wait here for you." } },
            choices = Array.Empty<object>()
        }, author.Token);

        var lines = resave.Json["lines"]!.AsArray();
        Assert.Equal(["questions"], lines[0]!["grammarTags"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Equal(["future_will"], lines[1]!["grammarTags"]!.AsArray().Select(t => t!.GetValue<string>()));
    }

    [Fact]
    public async Task RuleLines_AreSavedWithoutRating_AndStudentsKeepRulesInDictionary()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var story = await api.CreateStory(author);

        var unknownCode = await api.Put($"/stories/{story.Id}/scenes/{story.EndSceneId}", new
        {
            title = "End",
            characters = Array.Empty<object>(),
            lines = new object[] { new { kind = "Rule", text = "Пояснення", ruleTitle = "Правило", ruleCode = "future_perfect" } },
            choices = Array.Empty<object>()
        }, author.Token);
        Assert.Equal(HttpStatusCode.BadRequest, unknownCode.Status);

        var noTitle = await api.Put($"/stories/{story.Id}/scenes/{story.EndSceneId}", new
        {
            title = "End",
            characters = Array.Empty<object>(),
            lines = new object[] { new { kind = "Rule", text = "Пояснення" } },
            choices = Array.Empty<object>()
        }, author.Token);
        Assert.Equal(HttpStatusCode.BadRequest, noTitle.Status);

        var saved = await api.Put($"/stories/{story.Id}/scenes/{story.EndSceneId}", new
        {
            title = "End",
            characters = Array.Empty<object>(),
            lines = new object[]
            {
                new { speaker = "Guard", text = "Will you show me your ticket?" },
                new { kind = "Rule", speaker = "Guard", text = "Finished actions in the past.", ruleTitle = "Past Simple", ruleExample = "I lost it yesterday.", ruleCode = "past_simple", ruleTitleUk = "Минулий час", ruleTextUk = "Дія в минулому." }
            },
            choices = Array.Empty<object>()
        }, author.Token);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        var rule = saved.Json["lines"]!.AsArray()[1]!;
        Assert.Equal("Rule", rule["kind"]!.GetValue<string>());
        Assert.Equal("", rule["speaker"]!.GetValue<string>());
        Assert.False(rule["levelChecked"]!.GetValue<bool>());
        Assert.Equal("past_simple", rule["ruleCode"]!.GetValue<string>());
        Assert.Equal("Дія в минулому.", rule["ruleTextUk"]!.GetValue<string>());
        Assert.True(saved.Json["lines"]!.AsArray()[0]!["levelChecked"]!.GetValue<bool>());

        var rated = await api.Post($"/stories/{story.Id}/rate-lines", null, author.Token);
        Assert.Equal(0, rated.Json["pending"]!.GetValue<int>());

        var first = await api.Post("/rules", new { title = "Past Simple", text = "Finished actions.", example = "I lost it.", code = "past_simple", titleUk = "Минулий час", textUk = "Дія в минулому.", storyId = story.Id }, student.Token);
        var again = await api.Post("/rules", new { title = "Past Simple", text = "Updated explanation.", textUk = "Оновлене пояснення.", storyId = story.Id }, student.Token);
        Assert.Equal(first.Json["id"]!.GetValue<Guid>(), again.Json["id"]!.GetValue<Guid>());

        var mine = (await api.Get("/rules", student.Token)).Json.AsArray();
        Assert.Single(mine);
        Assert.Equal("Updated explanation.", mine[0]!["text"]!.GetValue<string>());
        Assert.Equal("Оновлене пояснення.", mine[0]!["textUk"]!.GetValue<string>());
        Assert.Empty((await api.Get("/rules", author.Token)).Json.AsArray());

        var foreign = await api.Delete($"/rules/{first.Json["id"]}", token: author.Token);
        Assert.Equal(HttpStatusCode.NotFound, foreign.Status);
        var removed = await api.Delete($"/rules/{first.Json["id"]}", token: student.Token);
        Assert.Equal(HttpStatusCode.NoContent, removed.Status);
    }

    [Fact]
    public async Task GrammarTags_AreFixed_LimitedToThree_AndFilterTheLibrary()
    {
        var author = await api.Register("Author");
        var student = await api.Register();
        var grammar = (await api.Get("/tags")).Json.AsArray().Where(t => t!["kind"]!.GetValue<string>() == "Grammar").ToList();
        var ids = grammar.Select(t => t!["id"]!.GetValue<int>()).ToList();

        Assert.Equal(16, grammar.Count);
        Assert.Contains(grammar, t => t!["code"]!.GetValue<string>() == "past_simple" && t["name"]!.GetValue<string>() == "Past Simple");

        var custom = await api.Post("/tags", new { name = "Future Perfect", kind = "Grammar" }, author.Token);
        Assert.Equal(HttpStatusCode.BadRequest, custom.Status);

        var story = await api.CreateStory(author);
        var full = (await api.Get($"/stories/{story.Id}", author.Token)).Json;
        object Body(IEnumerable<int> tagIds) => new
        {
            title = full["title"]!.GetValue<string>(),
            description = "",
            level = "A2",
            priceCrystals = 0,
            tagIds = tagIds.Prepend(1).ToArray(),
            words = Array.Empty<object>()
        };
        var tooMany = await api.Put($"/stories/{story.Id}", Body(ids.Take(4)), author.Token);
        var three = await api.Put($"/stories/{story.Id}", Body(ids.Take(3)), author.Token);
        await api.Post($"/stories/{story.Id}/publish", null, author.Token);
        var withGrammar = await api.Get($"/stories?grammarId={ids[0]}", student.Token);
        var otherGrammar = await api.Get($"/stories?grammarId={ids[5]}", student.Token);

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.Status);
        Assert.Equal(HttpStatusCode.OK, three.Status);
        Assert.Contains(withGrammar.Json.AsArray(), s => s!["id"]!.GetValue<Guid>() == story.Id);
        Assert.DoesNotContain(otherGrammar.Json.AsArray(), s => s!["id"]!.GetValue<Guid>() == story.Id);
    }

    [Fact]
    public async Task GrammarInfo_IsProxiedForAuthors()
    {
        var author = await api.Register("Author");
        var info = await api.Get("/ml/grammar", author.Token);

        Assert.Equal(HttpStatusCode.OK, info.Status);
        Assert.Equal("fake-grammar", info.Json["model"]!.GetValue<string>());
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
