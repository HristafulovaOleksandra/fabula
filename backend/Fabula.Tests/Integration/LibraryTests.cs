using System.Net;
using Fabula.Api.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Fabula.Tests.Integration;

[Collection(ApiCollection.Name)]
public class LibraryTests(FabulaFactory factory)
{
    private readonly Api api = new(factory);

    private string? LocalFile(string publicPath) => factory.Services.GetRequiredService<ImageStorage>().LocalPath(publicPath);

    [Fact]
    public async Task OnlyAdmin_ManagesLibrary_AndAuthorsSeeCategories()
    {
        var admin = await api.RegisterAdmin();
        var author = await api.Register("Author");
        var category = Api.Unique("Космос");

        var forbidden = await api.Upload("/admin/library/backgrounds", new Dictionary<string, string> { ["name"] = "Moon", ["category"] = category }, author.Token);
        var added = await api.Upload("/admin/library/backgrounds", new Dictionary<string, string> { ["name"] = "Moon", ["category"] = category }, admin.Token);
        var visible = (await api.Get("/backgrounds", author.Token)).Json.AsArray();
        var own = await api.Upload("/backgrounds", new Dictionary<string, string> { ["name"] = "Mine" }, admin.Token);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.Status);
        Assert.Equal(HttpStatusCode.OK, added.Status);
        Assert.StartsWith("/uploads/library/backgrounds/", added.Json["imagePath"]!.GetValue<string>());
        var moon = visible.Single(b => b!["id"]!.GetValue<Guid>() == added.Json["id"]!.GetValue<Guid>())!;
        Assert.Equal(category, moon["category"]!.GetValue<string>());
        Assert.True(moon["isLibrary"]!.GetValue<bool>());
        Assert.False(own.Json["isLibrary"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Get("/admin/library", author.Token)).Status);
        Assert.Contains(category, (await api.Get("/admin/library", admin.Token)).Json["categories"]!.AsArray().Select(c => c!.GetValue<string>()));
    }

    [Fact]
    public async Task LibraryUpload_RejectsImagesThatAreNotForAllAges()
    {
        var admin = await api.RegisterAdmin();
        var unsafeImage = Api.TinyPng.Concat(System.Text.Encoding.ASCII.GetBytes(FakeMlHandler.UnsafeImageMarker)).ToArray();

        var background = await api.Upload("/admin/library/backgrounds", new Dictionary<string, string> { ["name"] = "Bad" }, admin.Token, bytes: unsafeImage);
        var character = await api.Upload("/admin/library/characters", new Dictionary<string, string> { ["name"] = "Bad" }, admin.Token, bytes: unsafeImage);
        var library = (await api.Get("/admin/library", admin.Token)).Json;

        Assert.Equal(HttpStatusCode.BadRequest, background.Status);
        Assert.Equal(HttpStatusCode.BadRequest, character.Status);
        Assert.DoesNotContain(library["backgrounds"]!.AsArray(), b => b!["name"]!.GetValue<string>() == "Bad");
        Assert.DoesNotContain(library["characters"]!.AsArray(), c => c!["name"]!.GetValue<string>() == "Bad");
    }

    [Fact]
    public async Task UsedBackground_IsHiddenFromLibrary_ButStaysInScene()
    {
        var admin = await api.RegisterAdmin();
        var author = await api.Register("Author");
        var used = (await api.Upload("/admin/library/backgrounds", new Dictionary<string, string> { ["name"] = "Used" }, admin.Token)).Json;
        var unused = (await api.Upload("/admin/library/backgrounds", new Dictionary<string, string> { ["name"] = "Unused" }, admin.Token)).Json;
        var usedId = used["id"]!.GetValue<Guid>();
        var story = await api.CreateStory(author);
        var scene = new { title = "End", backgroundId = (Guid?)usedId, characters = Array.Empty<object>(), lines = Array.Empty<object>(), choices = Array.Empty<object>() };
        Assert.Equal(HttpStatusCode.OK, (await api.Put($"/stories/{story.Id}/scenes/{story.EndSceneId}", scene, author.Token)).Status);

        await api.Delete($"/admin/library/backgrounds/{usedId}", null, admin.Token);
        await api.Delete($"/admin/library/backgrounds/{unused["id"]!.GetValue<Guid>()}", null, admin.Token);
        var resave = await api.Put($"/stories/{story.Id}/scenes/{story.EndSceneId}", scene, author.Token);
        var other = await api.CreateStory(author);
        var reuse = await api.Put($"/stories/{other.Id}/scenes/{other.EndSceneId}", scene, author.Token);
        var library = (await api.Get("/backgrounds", author.Token)).Json.AsArray().Select(b => b!["id"]!.GetValue<Guid>()).ToList();

        Assert.Equal(HttpStatusCode.OK, resave.Status);
        Assert.Equal(used["imagePath"]!.GetValue<string>(), resave.Json["backgroundImagePath"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.BadRequest, reuse.Status);
        Assert.DoesNotContain(usedId, library);
        Assert.NotNull(LocalFile(used["imagePath"]!.GetValue<string>()));
        Assert.Null(LocalFile(unused["imagePath"]!.GetValue<string>()));
    }

    [Fact]
    public async Task LibraryCharacter_IsCopiedIntoStory_AndKeepsPicturesAfterRemoval()
    {
        var admin = await api.RegisterAdmin();
        var author = await api.Register("Author");
        var created = (await api.Upload("/admin/library/characters", new Dictionary<string, string> { ["name"] = "Cat", ["category"] = "Тварини" }, admin.Token)).Json;
        var characterId = created["id"]!.GetValue<Guid>();
        var withState = await api.Upload($"/admin/library/characters/{characterId}/states", new Dictionary<string, string> { ["key"] = "thinking" }, admin.Token);
        var story = await api.CreateStory(author);

        var first = await api.Post($"/stories/{story.Id}/characters/from-library", new { libraryCharacterId = characterId }, author.Token);
        var second = await api.Post($"/stories/{story.Id}/characters/from-library", new { libraryCharacterId = characterId }, author.Token);
        var states = first.Json["states"]!.AsArray();
        var rename = await api.Put($"/stories/{story.Id}/characters/{first.Json["id"]!.GetValue<Guid>()}", new
        {
            name = "Whiskers",
            states = states.Select(s => new { id = s!["id"]!.GetValue<Guid>(), key = s["key"]!.GetValue<string>(), imagePath = s["imagePath"]!.GetValue<string>() })
        }, author.Token);
        var neutral = states.Single(s => s!["key"]!.GetValue<string>() == "neutral")!["imagePath"]!.GetValue<string>();
        var removed = await api.Delete($"/admin/library/characters/{characterId}", null, admin.Token);
        var library = (await api.Get("/library/characters", author.Token)).Json.AsArray();

        Assert.Equal(2, withState.Json["states"]!.AsArray().Count);
        Assert.Equal("Cat", first.Json["name"]!.GetValue<string>());
        Assert.Equal("Cat 2", second.Json["name"]!.GetValue<string>());
        Assert.Equal(["neutral", "thinking"], states.Select(s => s!["key"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.OK, rename.Status);
        Assert.Equal(HttpStatusCode.NoContent, removed.Status);
        Assert.DoesNotContain(library, c => c!["id"]!.GetValue<Guid>() == characterId);
        Assert.NotNull(LocalFile(neutral));
    }
}
