using System.Net;

namespace Fabula.Tests.Integration;

[Collection(ApiCollection.Name)]
public class AuthTests(FabulaFactory factory)
{
    private readonly Api api = new(factory);

    [Fact]
    public async Task Register_NewStudent_GetsTokenAndWelcomeBonus()
    {
        var student = await api.Register();

        var wallet = await api.Get("/wallet", student.Token);

        Assert.Equal(HttpStatusCode.OK, wallet.Status);
        Assert.Equal(50, wallet.Json["balance"]!.GetValue<int>());
        Assert.Equal(0, wallet.Json["streak"]!["current"]!.GetValue<int>());
    }

    [Fact]
    public async Task Register_AsAdmin_IsForbidden()
    {
        var reply = await api.Post("/auth/register", new
        {
            email = "self-admin@test.local",
            username = Api.Unique("selfadmin"),
            password = Api.Password,
            birthDate = "1990-01-01",
            displayName = "Admin",
            role = "Admin"
        });

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
    }

    [Theory]
    [InlineData("2024-01-01")]
    [InlineData("1900-01-01")]
    public async Task Register_ImpossibleAge_IsRejected(string birthDate)
    {
        var username = Api.Unique("age");
        var reply = await api.Post("/auth/register", new
        {
            email = $"{username}@test.local",
            username,
            password = Api.Password,
            birthDate,
            displayName = "Age"
        });

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
    }

    [Fact]
    public async Task Register_SameEmailTwice_IsConflict()
    {
        var first = await api.Register();
        var reply = await api.Post("/auth/register", new
        {
            email = $"{first.Username}@test.local",
            username = Api.Unique("copy"),
            password = Api.Password,
            birthDate = "2000-01-01",
            displayName = "Copy"
        });

        Assert.Equal(HttpStatusCode.Conflict, reply.Status);
    }

    [Fact]
    public async Task Login_ByNicknameOrEmail_AndWrongPasswordFails()
    {
        var student = await api.Register();

        var byNick = await api.Post("/auth/login", new { login = "@" + student.Username.ToUpperInvariant(), password = Api.Password });
        var byEmail = await api.Post("/auth/login", new { login = $"{student.Username}@test.local", password = Api.Password });
        var wrong = await api.Post("/auth/login", new { login = student.Username, password = "wrong-password" });

        Assert.Equal(HttpStatusCode.OK, byNick.Status);
        Assert.Equal(HttpStatusCode.OK, byEmail.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Status);
    }

    [Fact]
    public async Task Me_DoesNotExposePasswordHash()
    {
        var student = await api.Register();

        var me = await api.Get("/auth/me", student.Token);

        Assert.Equal(HttpStatusCode.OK, me.Status);
        Assert.DoesNotContain("password", me.Json.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_TooOftenFromOneAddress_IsLimited()
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 31; i++)
        {
            var reply = await api.Send(HttpMethod.Post, "/auth/login", new { login = "nobody_here", password = "wrong-password" }, ip: "10.250.0.1");
            statuses.Add(reply.Status);
        }

        Assert.All(statuses.Take(30), status => Assert.Equal(HttpStatusCode.Unauthorized, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task BlockedUser_TokenStopsWorking_AndLoginIsRefused()
    {
        var admin = await api.RegisterAdmin();
        var student = await api.Register();

        var block = await api.Put($"/admin/users/{student.Id}/blocked", new { blocked = true }, admin.Token);
        var me = await api.Get("/auth/me", student.Token);
        var login = await api.Post("/auth/login", new { login = student.Username, password = Api.Password });

        Assert.Equal(HttpStatusCode.NoContent, block.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, me.Status);
        Assert.Equal(HttpStatusCode.Forbidden, login.Status);
    }

    [Theory]
    [InlineData("Student", "/admin/queue", HttpStatusCode.Forbidden)]
    [InlineData("Author", "/admin/queue", HttpStatusCode.Forbidden)]
    [InlineData("Author", "/admin/ml-stats", HttpStatusCode.Forbidden)]
    [InlineData("Student", "/studio/overview", HttpStatusCode.Forbidden)]
    [InlineData("Author", "/studio/overview", HttpStatusCode.OK)]
    public async Task Roles_LimitAccess(string role, string path, HttpStatusCode expected)
    {
        var account = await api.Register(role);

        var reply = await api.Get(path, account.Token);

        Assert.Equal(expected, reply.Status);
    }

    [Fact]
    public async Task Student_CannotInviteOrAssign()
    {
        var student = await api.Register();
        var classmate = await api.Register();

        var invite = await api.Post("/teaching/invitations", new { emailOrUsername = classmate.Username }, student.Token);
        var assign = await api.Post("/assignments", new { studentId = classmate.Id, storyId = Guid.NewGuid() }, student.Token);
        var report = await api.Get($"/assignments/{Guid.NewGuid()}/report", student.Token);

        Assert.Equal(HttpStatusCode.Forbidden, invite.Status);
        Assert.Equal(HttpStatusCode.Forbidden, assign.Status);
        Assert.Equal(HttpStatusCode.Forbidden, report.Status);
    }

    [Fact]
    public async Task Anonymous_CannotCreateStories()
    {
        var reply = await api.Post("/stories", new { title = "X", level = "A1", priceCrystals = 0 });

        Assert.Equal(HttpStatusCode.Unauthorized, reply.Status);
    }

    [Fact]
    public async Task Student_CannotCreateStories()
    {
        var student = await api.Register();

        var reply = await api.Post("/stories", new { title = "X", level = "A1", priceCrystals = 0 }, student.Token);

        Assert.Equal(HttpStatusCode.Forbidden, reply.Status);
    }
}
