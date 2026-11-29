using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Fabula.Api.Data;
using Fabula.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fabula.Tests.Integration;

public record Account(string Token, Guid Id, string Username);

public record Reply(HttpStatusCode Status, JsonNode? Body)
{
    public JsonNode Json => Body ?? throw new InvalidOperationException($"Порожня відповідь ({Status}).");
}

public class Api(FabulaFactory factory)
{
    private readonly HttpClient client = factory.CreateClient();
    public const string Password = "secret-pass-1";

    public async Task<Reply> Send(HttpMethod method, string path, object? body = null, string? token = null, string? ip = null)
    {
        using var request = new HttpRequestMessage(method, "/api" + path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (ip is not null)
        {
            request.Headers.Add(FabulaFactory.TestIpHeader, ip);
        }

        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        JsonNode? json = null;
        if (text.Length > 0 && (text[0] == '{' || text[0] == '['))
        {
            json = JsonNode.Parse(text);
        }

        return new Reply(response.StatusCode, json);
    }

    public static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public async Task<Reply> Upload(string path, IReadOnlyDictionary<string, string> fields, string token, string fileName = "picture.png", byte[]? bytes = null)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
        {
            form.Add(new StringContent(value), name);
        }

        form.Add(new ByteArrayContent(bytes ?? TinyPng), "file", fileName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api" + path) { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return new Reply(response.StatusCode, text.Length > 0 && text[0] is '{' or '[' ? JsonNode.Parse(text) : null);
    }

    public Task<Reply> Get(string path, string? token = null) => Send(HttpMethod.Get, path, null, token);

    public Task<Reply> Post(string path, object? body = null, string? token = null) => Send(HttpMethod.Post, path, body, token);

    public Task<Reply> Put(string path, object? body = null, string? token = null) => Send(HttpMethod.Put, path, body, token);

    public Task<Reply> Delete(string path, object? body = null, string? token = null) => Send(HttpMethod.Delete, path, body, token);

    public static string Unique(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..Math.Min(30, prefix.Length + 13)];

    public async Task<Account> Register(string role = "Student", string birthDate = "2000-01-01")
    {
        var username = Unique(role.ToLowerInvariant());
        var reply = await Post("/auth/register", new
        {
            email = $"{username}@test.local",
            username,
            password = Password,
            birthDate,
            displayName = username,
            role
        });
        Assert.Equal(HttpStatusCode.OK, reply.Status);
        return new Account(reply.Json["token"]!.GetValue<string>(), reply.Json["user"]!["id"]!.GetValue<Guid>(), username);
    }

    public async Task<Account> RegisterAdmin()
    {
        var account = await Register("Author");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FabulaDbContext>();
            await db.Users.Where(u => u.Id == account.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.Role, UserRole.Admin));
        }

        var login = await Post("/auth/login", new { login = account.Username, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.Status);
        return account with { Token = login.Json["token"]!.GetValue<string>() };
    }

    public async Task<PublishedStory> CreateStory(Account author, string level = "A2", string firstLine = "Excuse me, where can I buy a ticket?", string secondLine = "The ticket office is next to the cafe.")
    {
        var story = await Post("/stories", new
        {
            title = "Test story",
            description = "Integration test",
            level,
            priceCrystals = 0,
            tagIds = new[] { 1 },
            words = new[] { new { word = "ticket", translation = "квиток" } }
        }, author.Token);
        Assert.Equal(HttpStatusCode.Created, story.Status);
        var storyId = story.Json["id"]!.GetValue<Guid>();
        var start = (await Post($"/stories/{storyId}/scenes", new { title = "Start" }, author.Token)).Json["id"]!.GetValue<Guid>();
        var end = (await Post($"/stories/{storyId}/scenes", new { title = "End" }, author.Token)).Json["id"]!.GetValue<Guid>();
        var first = await Put($"/stories/{storyId}/scenes/{start}", new
        {
            title = "Start",
            characters = Array.Empty<object>(),
            lines = new object[] { new { speaker = "Anna", text = firstLine }, new { speaker = "", text = "Yes." } },
            choices = new object[]
            {
                new { text = "Go to the ticket office", nextSceneId = (Guid?)end, priceCrystals = 0 },
                new { text = "Ask again", nextSceneId = (Guid?)end, priceCrystals = 10 }
            }
        }, author.Token);
        Assert.Equal(HttpStatusCode.OK, first.Status);
        var second = await Put($"/stories/{storyId}/scenes/{end}", new
        {
            title = "End",
            characters = Array.Empty<object>(),
            lines = new object[] { new { speaker = "Guard", text = secondLine } },
            choices = Array.Empty<object>()
        }, author.Token);
        Assert.Equal(HttpStatusCode.OK, second.Status);
        return new PublishedStory(storyId, start, end, first.Json["choices"]![0]!["id"]!.GetValue<Guid>(), first.Json["choices"]![1]!["id"]!.GetValue<Guid>());
    }

    public async Task<JsonNode> Play(Account player, PublishedStory story, Guid? choiceId = null)
    {
        var session = await Post($"/play/{story.Id}/start", null, player.Token);
        Assert.Equal(HttpStatusCode.OK, session.Status);
        var sessionId = session.Json["sessionId"]!.GetValue<Guid>();
        var choice = await Post($"/play/sessions/{sessionId}/choice", new { choiceId = choiceId ?? story.FreeChoiceId }, player.Token);
        Assert.Equal(HttpStatusCode.OK, choice.Status);
        var summary = await Post($"/play/sessions/{sessionId}/finish", null, player.Token);
        Assert.Equal(HttpStatusCode.OK, summary.Status);
        return summary.Json;
    }
}

public record PublishedStory(Guid Id, Guid StartSceneId, Guid EndSceneId, Guid FreeChoiceId, Guid PaidChoiceId);
