using Fabula.Api.Auth;
using Fabula.Api.Data;
using Fabula.Api.Dictionary;
using Fabula.Api.Economy;
using Fabula.Api.Ml;
using Fabula.Api.Moderation;
using Fabula.Api.Placement;
using Fabula.Api.Email;
using Fabula.Api.Entities;
using Fabula.Api.Storage;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

DotNetEnv.Env.TraversePath().NoClobber().Load();

var builder = WebApplication.CreateBuilder(args);

string RequiredEnvironment(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Змінна середовища {name} не задана. Скопіюй .env.example у .env і заповни значення.");

var connectionString =
    $"Host={Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "localhost"};" +
    $"Port={Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5432"};" +
    $"Database={RequiredEnvironment("POSTGRES_DB")};" +
    $"Username={RequiredEnvironment("POSTGRES_USER")};" +
    $"Password={RequiredEnvironment("POSTGRES_PASSWORD")}";

var jwtSecret = RequiredEnvironment("JWT_SECRET");
if (jwtSecret.Length < 32)
{
    throw new InvalidOperationException("JWT_SECRET має містити щонайменше 32 символи.");
}

var jwt = new JwtSettings(jwtSecret, "fabula-api", "fabula-frontend", TimeSpan.FromDays(7));
var uploadsPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", "uploads"));

builder.Services.AddDbContext<FabulaDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton(new ImageStorage(uploadsPath));
builder.Services.AddSingleton(builder.Configuration.GetSection("Learning").Get<Fabula.Api.Placement.LearningSettings>()
    ?? new Fabula.Api.Placement.LearningSettings(5));
builder.Services.AddSingleton(builder.Configuration.GetSection("Trust").Get<Fabula.Api.Moderation.TrustSettings>()
    ?? new Fabula.Api.Moderation.TrustSettings(180, 3, 2, 2, 3, 0.5, 3, 0.25));
builder.Services.AddSingleton(builder.Configuration.GetSection("Economy").Get<EconomySettings>()
    ?? throw new InvalidOperationException("У appsettings.json немає розділу Economy."));
builder.Services.AddSingleton(new WordDictionary(Path.Combine(AppContext.BaseDirectory, "Resources", "en-uk.tsv")));
builder.Services.AddSingleton(new QuizWords(Path.Combine(AppContext.BaseDirectory, "Resources", "quiz-words.tsv")));
builder.Services.AddSingleton<QuizDistractors>();
builder.Services.AddSingleton(PlacementTest.Load(Path.Combine(AppContext.BaseDirectory, "Resources", "placement-test.csv")));
builder.Services.AddSingleton(SmtpSettings.FromEnvironment());
builder.Services.AddSingleton<EmailSender>();
builder.Services.AddScoped<PasswordResetService>();
builder.Services.AddScoped<EmailChangeService>();
builder.Services.AddScoped<WalletService>();
builder.Services.AddScoped<AuthorTrust>();
builder.Services.AddScoped<StoryModeration>();
builder.Services.AddHostedService<PublishedStoriesCheck>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimits.Auth, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy(RateLimits.Ml, context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy(RateLimits.Tts, context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 90, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddHttpClient<Fabula.Api.Tts.TtsClient>(client =>
{
    client.BaseAddress = new Uri(Environment.GetEnvironmentVariable("TTS_SERVICE_URL") is { Length: > 0 } url ? url : "http://localhost:8001");
    client.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddSingleton<Fabula.Api.Tts.TtsCache>();
builder.Services.AddSingleton<Fabula.Api.Tts.TtsWarmupQueue>();
builder.Services.AddHostedService<Fabula.Api.Tts.TtsWarmupService>();
builder.Services.AddHttpClient<MlClient>(client =>
{
    client.BaseAddress = new Uri(Environment.GetEnvironmentVariable("ML_SERVICE_URL") is { Length: > 0 } url ? url : "http://localhost:8000");
    client.Timeout = TimeSpan.FromSeconds(90);
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SigningKey,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<FabulaDbContext>();
                var userId = context.Principal!.UserId();
                var account = await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.IsBlocked, u.Role })
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                if (account is null || account.IsBlocked || !context.Principal!.IsInRole(account.Role.ToString()))
                {
                    context.Fail("Обліковий запис заблоковано або змінено.");
                }
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.CanAuthor, policy => policy.RequireRole(nameof(UserRole.Author), nameof(UserRole.Admin)))
    .AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(nameof(UserRole.Admin)));

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Components ??= new Microsoft.OpenApi.OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, Microsoft.OpenApi.IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new Microsoft.OpenApi.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    };
    return Task.CompletedTask;
}));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<FabulaDbContext>().Database.Migrate();
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("Fabula API").AddPreferredSecuritySchemes("Bearer"));
}

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = ImageStorage.PublicPrefix
});
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
