using System.ComponentModel.DataAnnotations;
using Fabula.Api.Auth;
using Fabula.Api.Contracts;
using Fabula.Api.Data;
using Fabula.Api.Entities;
using Fabula.Api.Moderation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

public record QueueStoryDto(Guid Id, string Title, string AuthorUsername, StoryStatus Status, AgeRating AgeRating, StoryVisibility Visibility);

public record QueueTagDto(int Id, string Name, TagKind Kind, ModerationStatus Status, string? CreatorUsername);

public record QueueItemDto(
    Guid Id,
    ModerationTarget TargetType,
    ModerationStatus Status,
    string Reason,
    string AuthorMessage,
    string ResolutionNote,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    string? ReviewedBy,
    QueueStoryDto? Story,
    QueueTagDto? Tag);

public record QueueDecisionRequest([MaxLength(1000)] string? Note);

public record ContentDecisionRequest([MaxLength(2000)] string Content, AgeRating Age, bool Blocked);

public record StoryDecisionRequest(
    bool Block,
    AgeRating? StoryAge,
    [MaxLength(300)] IReadOnlyList<ContentDecisionRequest>? Items,
    [MaxLength(1000)] string? Note);

public record AdminUserDto(
    Guid Id,
    string Username,
    string Email,
    UserRole Role,
    bool IsBlocked,
    bool IsTeacher,
    int StoryCount,
    DateTime CreatedAt,
    AvatarDto Avatar,
    AuthorTrustInfo? Trust);

public record UserRoleRequest(UserRole Role);

public record UserBlockRequest(bool Blocked);

public record PopularStoryDto(StorySummaryDto Story, int Readers);

public record AdminOverviewDto(
    int Users,
    int Students,
    int Authors,
    int Admins,
    int NewUsersWeek,
    int BlockedUsers,
    int PublishedStories,
    int DraftStories,
    int FinishedWeek,
    int FinishedTotal,
    int OpenQueue,
    IReadOnlyList<PopularStoryDto> Popular);

[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin")]
public class AdminController(FabulaDbContext db, StoryModeration moderation, AuthorTrust trust) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<AdminOverviewDto>> Overview(CancellationToken cancellationToken)
    {
        var weekAgo = DateTime.UtcNow.AddDays(-7);
        var roles = await db.Users.GroupBy(u => u.Role).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        int CountRole(UserRole role) => roles.FirstOrDefault(r => r.Key == role)?.Count ?? 0;
        var newUsers = await db.Users.CountAsync(u => u.CreatedAt >= weekAgo, cancellationToken);
        var blocked = await db.Users.CountAsync(u => u.IsBlocked, cancellationToken);
        var published = await db.Stories.CountAsync(s => s.Status == StoryStatus.Published, cancellationToken);
        var drafts = await db.Stories.CountAsync(s => s.Status == StoryStatus.Draft, cancellationToken);
        var finishedWeek = await db.GameSessions.CountAsync(g => g.FinishedAt != null && g.FinishedAt >= weekAgo, cancellationToken);
        var finishedTotal = await db.GameSessions.CountAsync(g => g.FinishedAt != null, cancellationToken);
        var openQueue = await db.ModerationItems.CountAsync(m => m.Status == ModerationStatus.Pending || m.Status == ModerationStatus.Appealed, cancellationToken);

        var readers = await db.GameSessions
            .Where(g => g.FinishedAt != null)
            .Join(db.Stories.Where(s => s.Status == StoryStatus.Published && s.Visibility == StoryVisibility.Public),
                g => g.StoryId, s => s.Id, (g, s) => new { g.StoryId, g.UserId, s.AuthorId })
            .Where(x => x.UserId != x.AuthorId)
            .Select(x => new { x.StoryId, x.UserId })
            .Distinct()
            .GroupBy(x => x.StoryId)
            .Select(g => new { StoryId = g.Key, Readers = g.Count() })
            .OrderByDescending(x => x.Readers)
            .Take(6)
            .ToListAsync(cancellationToken);
        var ids = readers.Select(r => r.StoryId).ToList();
        var stories = await db.Stories.AsNoTracking().Include(s => s.Author).Include(s => s.Tags).Include(s => s.Scenes)
            .Where(s => ids.Contains(s.Id)).AsSplitQuery().ToListAsync(cancellationToken);
        var popular = readers
            .Select(r => stories.FirstOrDefault(s => s.Id == r.StoryId) is { } story ? new PopularStoryDto(story.ToSummary(), r.Readers) : null)
            .OfType<PopularStoryDto>()
            .ToList();

        return new AdminOverviewDto(
            roles.Sum(r => r.Count), CountRole(UserRole.Student), CountRole(UserRole.Author), CountRole(UserRole.Admin),
            newUsers, blocked, published, drafts, finishedWeek, finishedTotal, openQueue, popular);
    }

    [HttpGet("queue")]
    public async Task<ActionResult<IReadOnlyList<QueueItemDto>>> Queue([FromQuery] bool history, CancellationToken cancellationToken)
    {
        var query = db.ModerationItems.AsNoTracking()
            .Where(m => m.TargetType == ModerationTarget.Story || m.TargetType == ModerationTarget.Tag);
        query = history
            ? query.Where(m => m.Status == ModerationStatus.Approved || m.Status == ModerationStatus.Rejected)
                .OrderByDescending(m => m.ReviewedAt).Take(50)
            : query.Where(m => m.Status == ModerationStatus.Pending || m.Status == ModerationStatus.Appealed)
                .OrderBy(m => m.CreatedAt);
        var items = await query.ToListAsync(cancellationToken);

        var storyIds = items.Where(m => m.TargetType == ModerationTarget.Story).Select(m => m.TargetId).ToList();
        var stories = await db.Stories.AsNoTracking().Include(s => s.Author)
            .Where(s => storyIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        var tagIds = items.Where(m => m.TagId != null).Select(m => m.TagId!.Value).ToList();
        var tags = await db.Tags.AsNoTracking().Where(t => tagIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, cancellationToken);
        var userIds = tags.Values.Select(t => t.CreatedById).OfType<Guid>()
            .Concat(items.Select(m => m.ReviewedById).OfType<Guid>())
            .Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);

        return Ok(items
            .Select(m =>
            {
                var story = m.TargetType == ModerationTarget.Story && stories.TryGetValue(m.TargetId, out var s)
                    ? new QueueStoryDto(s.Id, s.Title, s.Author?.Username ?? "", s.Status, s.AgeRating, s.Visibility)
                    : null;
                var tag = m.TagId is { } tagId && tags.TryGetValue(tagId, out var t)
                    ? new QueueTagDto(t.Id, t.Name, t.Kind, t.Status, t.CreatedById is { } creator ? names.GetValueOrDefault(creator) : null)
                    : null;
                return new QueueItemDto(
                    m.Id, m.TargetType, m.Status, m.Reason, m.AuthorMessage, m.ResolutionNote, m.CreatedAt, m.ReviewedAt,
                    m.ReviewedById is { } reviewer ? names.GetValueOrDefault(reviewer) : null, story, tag);
            })
            .Where(m => m.Story is not null || m.Tag is not null)
            .ToList());
    }

    [HttpPost("queue/{id:guid}/approve")]
    public Task<IActionResult> Approve(Guid id, QueueDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, new StoryDecisionRequest(false, null, null, request.Note), cancellationToken);

    [HttpPost("queue/{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, QueueDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, new StoryDecisionRequest(true, null, null, request.Note), cancellationToken);

    [HttpPost("queue/{id:guid}/decide")]
    public Task<IActionResult> Decide(Guid id, StoryDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, request, cancellationToken);

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> Users([FromQuery] string? q, [FromQuery] string? sort, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        var search = q?.Trim().TrimStart('@').ToLowerInvariant();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = LikePattern.Contains(search);
            query = query.Where(u => EF.Functions.ILike(u.Username, pattern, LikePattern.Escape) || EF.Functions.ILike(u.Email, pattern, LikePattern.Escape));
        }

        if (sort == "risk")
        {
            query = query.Where(u => u.Role != UserRole.Student);
        }

        var users = await query.OrderByDescending(u => u.CreatedAt).Take(sort == "risk" ? 500 : 50).ToListAsync(cancellationToken);
        var ids = users.Select(u => u.Id).ToList();
        var trustInfo = await trust.ForAuthorsAsync(users.Where(u => u.Role != UserRole.Student).Select(u => u.Id).ToList(), cancellationToken);
        if (sort == "risk")
        {
            users = users
                .OrderByDescending(u => trustInfo.TryGetValue(u.Id, out var info) ? RiskOrder(info.Level) : 0)
                .ThenByDescending(u => trustInfo.TryGetValue(u.Id, out var info) ? info.Flags : 0)
                .ThenByDescending(u => u.CreatedAt)
                .Take(50)
                .ToList();
        }

        var storyCounts = await db.Stories.Where(s => ids.Contains(s.AuthorId)).GroupBy(s => s.AuthorId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        var teachers = await db.TeacherIdsAsync(ids, cancellationToken);
        return Ok(users.Select(u => new AdminUserDto(
            u.Id, u.Username, u.Email, u.Role, u.IsBlocked, teachers.Contains(u.Id), storyCounts.GetValueOrDefault(u.Id), u.CreatedAt, AvatarDto.From(u),
            trustInfo.GetValueOrDefault(u.Id))).ToList());
    }

    private static int RiskOrder(TrustLevel level) => level switch
    {
        TrustLevel.Danger => 3,
        TrustLevel.Warning => 2,
        TrustLevel.Normal => 1,
        _ => 0
    };

    [HttpPut("users/{id:guid}/role")]
    public async Task<IActionResult> SetRole(Guid id, UserRoleRequest request, CancellationToken cancellationToken)
    {
        if (id == User.UserId())
        {
            return ValidationProblem("Свою роль змінити не можна.");
        }

        var updated = await db.Users.Where(u => u.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.Role, request.Role), cancellationToken);
        return updated == 0 ? NotFound() : NoContent();
    }

    [HttpPut("users/{id:guid}/blocked")]
    public async Task<IActionResult> SetBlocked(Guid id, UserBlockRequest request, CancellationToken cancellationToken)
    {
        if (id == User.UserId())
        {
            return ValidationProblem("Себе заблокувати не можна.");
        }

        var updated = await db.Users.Where(u => u.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.IsBlocked, request.Blocked), cancellationToken);
        return updated == 0 ? NotFound() : NoContent();
    }

    private async Task<IActionResult> DecideAsync(Guid id, StoryDecisionRequest request, CancellationToken cancellationToken)
    {
        var item = await db.ModerationItems.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        if (item.Status is not (ModerationStatus.Pending or ModerationStatus.Appealed))
        {
            return ValidationProblem("Це рішення вже ухвалено.");
        }

        var note = request.Note?.Trim() ?? "";
        var approved = true;
        var summary = "";
        if (item.TargetType == ModerationTarget.Story)
        {
            var (problem, blocked, text) = await DecideStoryAsync(item.TargetId, request, note, cancellationToken);
            if (problem is not null)
            {
                return problem;
            }

            approved = !blocked;
            summary = text;
        }
        else if (item.TagId is { } tagId)
        {
            approved = !request.Block;
            await db.Tags.Where(t => t.Id == tagId).ExecuteUpdateAsync(
                update => update.SetProperty(t => t.Status, approved ? ModerationStatus.Approved : ModerationStatus.Rejected), cancellationToken);
        }

        item.Status = approved ? ModerationStatus.Approved : ModerationStatus.Rejected;
        item.ResolutionNote = string.Join(" · ", new[] { note, summary }.Where(s => s.Length > 0));
        item.ReviewedById = User.UserId();
        item.ReviewedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<(IActionResult? Problem, bool Blocked, string Summary)> DecideStoryAsync(
        Guid storyId,
        StoryDecisionRequest request,
        string note,
        CancellationToken cancellationToken)
    {
        var story = await db.Stories.SingleOrDefaultAsync(s => s.Id == storyId, cancellationToken);
        var full = await StoryRepository.LoadFullAsync(db, storyId, cancellationToken);
        if (story is null || full is null)
        {
            return (NotFound(), false, "");
        }

        if (request.Block && request.Items is not { Count: > 0 })
        {
            story.Status = StoryStatus.Blocked;
            story.ModerationNote = note.Length > 0 ? $"Рішення модератора: {note}" : story.ModerationNote;
            return (null, true, "історію заблоковано");
        }

        var report = await moderation.CheckAsync(full, cancellationToken);
        if (!report.Available)
        {
            return (Problem(statusCode: StatusCodes.Status503ServiceUnavailable, detail: "ML-сервіс не відповідає, спробуй пізніше."), false, "");
        }

        var explicitItems = (request.Items ?? [])
            .GroupBy(i => i.Content)
            .ToDictionary(g => g.Key, g => g.Last());
        var existing = await db.ContentDecisions.Where(d => d.StoryId == storyId).ToListAsync(cancellationToken);
        var reviewer = User.UserId();
        var now = DateTime.UtcNow;
        var blockedPlaces = new List<string>();
        var changedAges = 0;
        foreach (var finding in report.Findings)
        {
            var content = finding.Text ?? finding.ImagePath;
            if (content is null)
            {
                continue;
            }

            AgeRating age;
            bool blocked;
            if (explicitItems.TryGetValue(content, out var chosen))
            {
                age = chosen.Age;
                blocked = chosen.Blocked;
            }
            else if (request.StoryAge is { } storyAge)
            {
                age = (AgeRating)Math.Min((int)finding.Age, (int)storyAge);
                blocked = false;
            }
            else
            {
                age = finding.Age;
                blocked = false;
            }

            if (blocked)
            {
                blockedPlaces.Add(finding.Location);
            }
            else if (age != finding.ModelAge)
            {
                changedAges++;
            }

            var hash = ContentHash(content);
            var decision = existing.FirstOrDefault(d => d.ContentHash == hash);
            if (decision is null)
            {
                decision = new ContentDecision { StoryId = storyId, Content = content, ContentHash = hash };
                db.ContentDecisions.Add(decision);
                existing.Add(decision);
            }

            decision.IsImage = finding.ImagePath is not null;
            decision.Location = finding.Location.Length > 300 ? finding.Location[..300] : finding.Location;
            decision.ModelAge = finding.ModelAge;
            decision.ModelVerdict = finding.ModelVerdict;
            decision.ModelReasons = finding.Reasons.ToList();
            decision.Age = age;
            decision.Blocked = blocked;
            decision.ReviewedById = reviewer;
            decision.DecidedAt = now;
        }

        story.AgeFloor = request.StoryAge;
        await db.SaveChangesAsync(cancellationToken);

        if (request.Block || blockedPlaces.Count > 0)
        {
            story.Status = StoryStatus.Blocked;
            var reason = blockedPlaces.Count > 0 ? $"неприпустимо: {string.Join("; ", blockedPlaces.Distinct().Take(10))}" : "";
            var text = string.Join(". ", new[] { note, reason }.Where(s => s.Length > 0));
            story.ModerationNote = text.Length > 0 ? $"Рішення модератора: {text}" : story.ModerationNote;
            return (null, true, blockedPlaces.Count > 0 ? $"заблоковано місць: {blockedPlaces.Count}" : "історію заблоковано");
        }

        full.AgeFloor = request.StoryAge;
        var final = await moderation.CheckAsync(full, cancellationToken);
        story.AgeRating = final.Available ? final.Age : report.Age;
        story.Status = StoryStatus.Published;
        story.ModerationNote = "";
        var parts = new List<string> { $"вік історії {AgePolicy.Label(story.AgeRating)}" };
        if (request.StoryAge is { } floor)
        {
            parts.Add($"вік задав адмін ({AgePolicy.Label(floor)})");
        }

        if (changedAges > 0)
        {
            parts.Add($"змінено вік місць: {changedAges}");
        }

        return (null, false, string.Join(", ", parts));
    }

    private static string ContentHash(string content) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(content)));
}
