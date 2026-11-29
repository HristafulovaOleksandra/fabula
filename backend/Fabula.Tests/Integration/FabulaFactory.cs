using System.Net;
using Fabula.Api.Data;
using Fabula.Api.Ml;
using Fabula.Api.Moderation;
using Fabula.Api.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Fabula.Tests.Integration;

public class FabulaFactory : WebApplicationFactory<Program>
{
    public const string TestIpHeader = "X-Test-Ip";
    private const string Database = "fabula_test";
    public static readonly string UploadsPath = Path.Combine(Path.GetTempPath(), "fabula_test_uploads");

    public FabulaFactory()
    {
        DotNetEnv.Env.TraversePath().NoClobber().Load();
        Environment.SetEnvironmentVariable("POSTGRES_DB", Database);
        Environment.SetEnvironmentVariable("POSTGRES_HOST", "127.0.0.1");
        Environment.SetEnvironmentVariable("ML_SERVICE_URL", "http://fake-ml");
        using var db = new FabulaDbContext(new DbContextOptionsBuilder<FabulaDbContext>().UseNpgsql(ConnectionString()).Options);
        db.Database.EnsureDeleted();
    }

    public static string ConnectionString() =>
        $"Host=127.0.0.1;Port={Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5432"};Database={Database};" +
        $"Username={Environment.GetEnvironmentVariable("POSTGRES_USER")};Password={Environment.GetEnvironmentVariable("POSTGRES_PASSWORD")}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            var check = services.Single(s => s.ImplementationType == typeof(PublishedStoriesCheck));
            services.Remove(check);
            services.Remove(services.Single(s => s.ImplementationType == typeof(Fabula.Api.Tts.TtsWarmupService)));
            services.AddHttpClient<MlClient>().ConfigurePrimaryHttpMessageHandler(() => new FakeMlHandler());
            services.AddHttpClient<Fabula.Api.Tts.TtsClient>().ConfigurePrimaryHttpMessageHandler(() => new FakeTtsHandler());
            services.AddTransient<IStartupFilter, TestIpStartupFilter>();
            services.Remove(services.Single(s => s.ServiceType == typeof(ImageStorage)));
            services.AddSingleton(new ImageStorage(UploadsPath));
        });
    }

    private class TestIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.TryGetValue(TestIpHeader, out var ip)
                    ? IPAddress.Parse(ip.ToString())
                    : new IPAddress(Random.Shared.NextInt64(0x0A000001, 0x0AFFFFFE));
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<FabulaFactory>
{
    public const string Name = "api";
}
