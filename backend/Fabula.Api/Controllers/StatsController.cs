using Fabula.Api.Auth;
using Fabula.Api.Data;
using Fabula.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

public enum StatsPeriod
{
    Month,
    All
}

public record StoryStatsDto(
    Guid StoryId,
    string Title,
    CefrLevel Level,
    DateTime FinishedAt,
    int Seconds,
    int NewWords,
    int LearnedWords,
    int UnderstandingCorrect,
    int UnderstandingTotal,
    bool Hard);

public record StudentStatsDto(
    string Username,
    StatsPeriod Period,
    DateTime? From,
    int StoriesCompleted,
    int Attempts,
    int? AverageSeconds,
    int UnderstandingCorrect,
    int UnderstandingTotal,
    int WordsAdded,
    int WordsLearned,
    int WordsInDictionary,
    int QuizAnswers,
    int QuizCorrect,
    int ActiveDays,
    int CurrentStreak,
    int LongestStreak,
    int HardWordsThreshold,
    IReadOnlyList<StoryStatsDto> Stories);

[ApiController]
[Authorize]
[Route("api/stats")]
public class StatsController(FabulaDbContext db) : ControllerBase
{
    public const int HardWordsThreshold = 8;
    private const int MonthDays = 30;

    [HttpGet]
    public Task<StudentStatsDto> Mine([FromQuery] StatsPeriod period = StatsPeriod.Month, CancellationToken cancellationToken = default) =>
        BuildAsync(User.UserId(), period, cancellationToken);

    [Authorize(Policy = Policies.CanAuthor)]
    [HttpGet("students/{studentId:guid}")]
    public async Task<ActionResult<StudentStatsDto>> Student(
        Guid studentId, [FromQuery] StatsPeriod period = StatsPeriod.Month, CancellationToken cancellationToken = default)
    {
        var teacherId = User.UserId();
        var linked = await db.TeachingLinks.AnyAsync(
            l => l.TeacherId == teacherId && l.StudentId == studentId && l.Status == TeachingStatus.Accepted, cancellationToken);
        return linked ? await BuildAsync(studentId, period, cancellationToken) : NotFound();
    }

    private async Task<StudentStatsDto> BuildAsync(Guid userId, StatsPeriod period, CancellationToken cancellationToken)
    {
        DateTime? from = period == StatsPeriod.Month ? DateTime.UtcNow.AddDays(-MonthDays) : null;
        var since = from ?? DateTime.MinValue;
        var username = await db.Users.Where(u => u.Id == userId).Select(u => u.Username).SingleAsync(cancellationToken);

        var sessions = await db.GameSessions.AsNoTracking()
            .Where(g => g.UserId == userId && g.StartedAt >= since)
            .ToListAsync(cancellationToken);
        var completed = sessions.Where(g => g.Completed && g.FinishedAt != null).OrderByDescending(g => g.FinishedAt).ToList();
        var understanding = await UnderstandingAsync(completed, cancellationToken);

        var latestPerStory = completed.GroupBy(g => g.StoryId).Select(g => g.First()).ToList();
        var storyIds = latestPerStory.Select(g => g.StoryId).ToList();
        var stories = await db.Stories.AsNoTracking()
            .Where(s => storyIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Title, s.Level })
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        var words = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId)
            .Select(w => new { w.SourceStoryId, w.FirstSeenAt, w.LearnedAt })
            .ToListAsync(cancellationToken);
        var wordsByStory = words.Where(w => w.SourceStoryId != null).ToLookup(w => w.SourceStoryId!.Value);

        var storyRows = latestPerStory
            .Where(g => stories.ContainsKey(g.StoryId))
            .Select(g =>
            {
                var story = stories[g.StoryId];
                var fromStory = wordsByStory[g.StoryId].ToList();
                var (correct, total) = understanding[g.Id];
                return new StoryStatsDto(
                    story.Id,
                    story.Title,
                    story.Level,
                    g.FinishedAt!.Value,
                    Seconds(g),
                    fromStory.Count,
                    fromStory.Count(w => w.LearnedAt != null),
                    correct,
                    total,
                    fromStory.Count >= HardWordsThreshold);
            })
            .ToList();

        var answers = await db.WordAnswers.AsNoTracking()
            .Where(a => a.UserId == userId && a.AnsweredAt >= since)
            .GroupBy(a => a.Correct)
            .Select(g => new { Correct = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var activeDays = await db.Transactions.CountAsync(
            t => t.UserId == userId && t.Reason == TransactionReason.DailyGoal && t.CreatedAt >= since, cancellationToken);
        var streak = await db.Streaks.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);

        return new StudentStatsDto(
            username,
            period,
            from,
            latestPerStory.Count,
            sessions.Count,
            completed.Count == 0 ? null : (int)Math.Round(completed.Average(Seconds)),
            understanding.Values.Sum(u => u.Correct),
            understanding.Values.Sum(u => u.Total),
            words.Count(w => w.FirstSeenAt >= since),
            words.Count(w => w.LearnedAt != null && w.LearnedAt >= since),
            words.Count,
            answers.Sum(a => a.Count),
            answers.Where(a => a.Correct).Sum(a => a.Count),
            activeDays,
            streak?.CurrentDays ?? 0,
            streak?.LongestDays ?? 0,
            HardWordsThreshold,
            storyRows);
    }

    private static int Seconds(GameSession session) =>
        (int)Math.Round((session.FinishedAt!.Value - session.StartedAt).TotalSeconds);

    private async Task<Dictionary<Guid, (int Correct, int Total)>> UnderstandingAsync(
        List<GameSession> sessions, CancellationToken cancellationToken)
    {
        var choiceIds = sessions.SelectMany(g => g.ChoiceIds).Distinct().ToList();
        var chosen = await db.Choices.AsNoTracking()
            .Where(c => choiceIds.Contains(c.Id))
            .Select(c => new { c.Id, c.SceneId, c.IsWrong })
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        var sceneIds = chosen.Values.Select(c => c.SceneId).Distinct().ToList();
        var understandingScenes = (await db.Choices.AsNoTracking()
            .Where(c => sceneIds.Contains(c.SceneId) && c.IsWrong)
            .Select(c => c.SceneId)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();

        return sessions.ToDictionary(g => g.Id, g =>
        {
            var picked = g.ChoiceIds.Where(chosen.ContainsKey).Select(id => chosen[id]).Where(c => understandingScenes.Contains(c.SceneId)).ToList();
            return (picked.Count(c => !c.IsWrong), picked.Count);
        });
    }
}
