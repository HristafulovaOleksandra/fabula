using System.ComponentModel.DataAnnotations;
using Fabula.Api.Auth;
using Fabula.Api.Contracts;
using Fabula.Api.Data;
using Fabula.Api.Economy;
using Fabula.Api.Entities;
using Fabula.Api.Notifications;
using Fabula.Api.Moderation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

public record CreateAssignmentRequest(Guid StudentId, Guid StoryId, DateOnly? DueDate, [MaxLength(300)] string? Note);

public enum AssignmentState
{
    Open,
    Overdue,
    Done
}

public record AssignmentDto(
    Guid Id,
    PublicUserDto Teacher,
    PublicUserDto Student,
    StorySummaryDto Story,
    DateOnly? DueDate,
    string Note,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    AssignmentState State);

public record ReportSessionDto(
    DateTime StartedAt,
    DateTime FinishedAt,
    int Seconds,
    IReadOnlyList<string> Scenes,
    IReadOnlyList<string> Choices,
    string? Ending,
    int Understanding,
    IReadOnlyList<ChoiceMistake> Mistakes);

public record ReportWordDto(
    string Word,
    string Translation,
    bool IsTarget,
    int TimesTapped,
    int QuizSeen,
    int QuizCorrect,
    bool Learned,
    DateTime AddedAt);

public record AssignmentReportDto(
    Guid Id,
    Guid StoryId,
    string StoryTitle,
    string StudentUsername,
    DateTime AssignedAt,
    DateOnly? DueDate,
    DateTime? CompletedAt,
    int Attempts,
    int FinishedAttempts,
    ReportSessionDto? Session,
    int TargetWordCount,
    int TargetWordsAdded,
    IReadOnlyList<ReportWordDto> Words);

[ApiController]
[Authorize]
[Route("api/assignments")]
public class AssignmentsController(FabulaDbContext db, WalletService wallet) : ControllerBase
{
    [Authorize(Policy = Policies.CanAuthor)]
    [HttpPost]
    public async Task<ActionResult<AssignmentDto>> Create(CreateAssignmentRequest request, CancellationToken cancellationToken)
    {
        var teacherId = User.UserId();
        var linked = await db.TeachingLinks.AnyAsync(
            l => l.TeacherId == teacherId && l.StudentId == request.StudentId && l.Status == TeachingStatus.Accepted, cancellationToken);
        if (!linked)
        {
            return ValidationProblem("Призначати історії можна лише своїм учням, які прийняли запрошення.");
        }

        var story = await db.Stories.AsNoTracking().SingleOrDefaultAsync(s => s.Id == request.StoryId && s.Status == StoryStatus.Published, cancellationToken);
        if (story is null || (story.Visibility == StoryVisibility.Private && story.AuthorId != teacherId))
        {
            return ValidationProblem("Призначити можна лише опубліковану історію (приватну – тільки свою).");
        }

        var studentBirth = await db.Users.Where(u => u.Id == request.StudentId).Select(u => u.BirthDate).SingleAsync(cancellationToken);
        if (story.AgeRating > AgePolicy.Allowed(studentBirth, wallet.Today()))
        {
            return ValidationProblem($"Ця історія для віку {AgePolicy.Label(story.AgeRating)} і не підходить цьому учневі за віком.");
        }

        if (request.DueDate is not null && request.DueDate < wallet.Today())
        {
            return ValidationProblem("Термін не може бути в минулому.");
        }

        var assignment = await db.Assignments.SingleOrDefaultAsync(
            a => a.StudentId == request.StudentId && a.StoryId == request.StoryId, cancellationToken);
        if (assignment is not null && assignment.CompletedAt is null)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, detail: "Цю історію вже призначено цьому учневі.");
        }

        if (assignment is null)
        {
            assignment = new Assignment { StudentId = request.StudentId, StoryId = request.StoryId };
            db.Assignments.Add(assignment);
        }

        assignment.TeacherId = teacherId;
        assignment.DueDate = request.DueDate;
        assignment.Note = request.Note?.Trim() ?? "";
        assignment.CreatedAt = DateTime.UtcNow;
        assignment.CompletedAt = null;
        var teacherName = await db.Users.Where(u => u.Id == teacherId).Select(u => u.Username).SingleAsync(cancellationToken);
        var due = request.DueDate is null ? "" : $", термін – до {request.DueDate:dd.MM.yyyy}";
        Notifier.Notify(db, request.StudentId, NotificationKind.AssignmentGiven,
            $"{teacherName} призначив(-ла) тобі домашнє завдання «{story.Title}»{due}.", $"/stories/{story.Id}");
        await db.SaveChangesAsync(cancellationToken);
        return Ok((await LoadAsync(a => a.Id == assignment.Id, cancellationToken)).Single());
    }

    [Authorize(Policy = Policies.CanAuthor)]
    [HttpGet("given")]
    public async Task<ActionResult<IReadOnlyList<AssignmentDto>>> Given(CancellationToken cancellationToken)
    {
        var teacherId = User.UserId();
        return Ok(await LoadAsync(a => a.TeacherId == teacherId, cancellationToken));
    }

    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<AssignmentDto>>> Mine(CancellationToken cancellationToken)
    {
        var studentId = User.UserId();
        var linkedTeachers = db.TeachingLinks
            .Where(l => l.StudentId == studentId && l.Status == TeachingStatus.Accepted)
            .Select(l => l.TeacherId);
        return Ok(await LoadAsync(a => a.StudentId == studentId && linkedTeachers.Contains(a.TeacherId), cancellationToken));
    }

    [Authorize(Policy = Policies.CanAuthor)]
    [HttpGet("{id:guid}/report")]
    public async Task<ActionResult<AssignmentReportDto>> Report(Guid id, CancellationToken cancellationToken)
    {
        var teacherId = User.UserId();
        var assignment = await db.Assignments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacherId, cancellationToken);
        if (assignment is null)
        {
            return NotFound();
        }

        var story = await db.Stories.AsNoTracking().FirstAsync(s => s.Id == assignment.StoryId, cancellationToken);
        var student = await db.Users.AsNoTracking().FirstAsync(u => u.Id == assignment.StudentId, cancellationToken);
        var sessions = await db.GameSessions.AsNoTracking()
            .Where(g => g.UserId == assignment.StudentId && g.StoryId == assignment.StoryId && g.StartedAt >= assignment.CreatedAt)
            .OrderBy(g => g.StartedAt)
            .ToListAsync(cancellationToken);
        var finished = sessions.Where(g => g.FinishedAt != null).OrderBy(g => g.FinishedAt).ToList();
        var completing = finished.FirstOrDefault();

        ReportSessionDto? sessionDto = null;
        if (completing is not null)
        {
            var sceneTitles = await db.Scenes.AsNoTracking()
                .Where(s => completing.ScenePath.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Title, cancellationToken);
            var choiceTexts = await db.Choices.AsNoTracking()
                .Where(c => completing.ChoiceIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Text, cancellationToken);
            var scenes = completing.ScenePath.Select(sceneId => sceneTitles.GetValueOrDefault(sceneId, "сцену видалено")).ToList();
            var choices = completing.ChoiceIds.Select(choiceId => choiceTexts.GetValueOrDefault(choiceId, "вибір видалено")).ToList();
            var understanding = await Notifier.UnderstandingAsync(db, completing.ChoiceIds, cancellationToken);
            sessionDto = new ReportSessionDto(
                completing.StartedAt,
                completing.FinishedAt!.Value,
                (int)Math.Round((completing.FinishedAt.Value - completing.StartedAt).TotalSeconds),
                scenes,
                choices,
                scenes.LastOrDefault(),
                understanding.Understanding,
                understanding.Mistakes);
        }

        var targetWords = await db.StoryWords.AsNoTracking()
            .Where(w => w.StoryId == assignment.StoryId)
            .Select(w => w.Word.ToLower())
            .ToListAsync(cancellationToken);
        var targetSet = targetWords.ToHashSet();
        var userWords = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == assignment.StudentId && w.SourceStoryId == assignment.StoryId)
            .OrderBy(w => w.FirstSeenAt)
            .ToListAsync(cancellationToken);
        var words = userWords
            .Select(w => new ReportWordDto(
                w.Lemma,
                w.Translation,
                targetSet.Contains(w.Lemma.ToLowerInvariant()) || targetSet.Contains(w.SurfaceForm.ToLowerInvariant()),
                w.TimesTapped,
                w.HistorySeen,
                w.HistoryCorrect,
                w.LearnedAt != null || w.MarkedKnown,
                w.FirstSeenAt))
            .ToList();

        return new AssignmentReportDto(
            assignment.Id,
            story.Id,
            story.Title,
            student.Username,
            assignment.CreatedAt,
            assignment.DueDate,
            assignment.CompletedAt,
            sessions.Count,
            finished.Count,
            sessionDto,
            targetSet.Count,
            words.Count(w => w.IsTarget),
            words);
    }

    [Authorize(Policy = Policies.CanAuthor)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var teacherId = User.UserId();
        var deleted = await db.Assignments.Where(a => a.Id == id && a.TeacherId == teacherId).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? NotFound() : NoContent();
    }

    private async Task<List<AssignmentDto>> LoadAsync(
        System.Linq.Expressions.Expression<Func<Assignment, bool>> filter, CancellationToken cancellationToken)
    {
        var assignments = await db.Assignments.AsNoTracking().Where(filter).ToListAsync(cancellationToken);
        var storyIds = assignments.Select(a => a.StoryId).Distinct().ToList();
        var userIds = assignments.SelectMany(a => new[] { a.TeacherId, a.StudentId }).Distinct().ToList();
        var stories = await db.Stories.AsNoTracking()
            .Include(s => s.Author).Include(s => s.Tags).Include(s => s.Scenes)
            .Where(s => storyIds.Contains(s.Id))
            .AsSplitQuery()
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, cancellationToken);
        var teachers = await db.TeacherIdsAsync(userIds, cancellationToken);
        var viewerId = User.UserId();
        var today = wallet.Today();

        PublicUserDto ToPublic(User user, bool viewerIsTeacher) =>
            new(user.Id, user.Username, NamePolicy.VisibleName(user, viewerId, viewerIsTeacher), teachers.Contains(user.Id), AvatarDto.From(user));

        return assignments
            .Where(a => stories.ContainsKey(a.StoryId))
            .Select(a => new AssignmentDto(
                a.Id,
                ToPublic(users[a.TeacherId], false),
                ToPublic(users[a.StudentId], a.TeacherId == viewerId),
                stories[a.StoryId].ToSummary(),
                a.DueDate,
                a.Note,
                a.CreatedAt,
                a.CompletedAt,
                a.CompletedAt is not null ? AssignmentState.Done
                    : a.DueDate is not null && a.DueDate < today ? AssignmentState.Overdue
                    : AssignmentState.Open))
            .OrderBy(a => a.State == AssignmentState.Done)
            .ThenBy(a => a.DueDate ?? DateOnly.MaxValue)
            .ThenByDescending(a => a.CreatedAt)
            .ToList();
    }
}
