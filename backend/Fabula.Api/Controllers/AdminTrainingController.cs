using System.Globalization;
using System.Text;
using Fabula.Api.Auth;
using Fabula.Api.Data;
using Fabula.Api.Entities;
using Fabula.Api.Ml;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

public record LevelPairCount(CefrLevel? Model, CefrLevel Correct, int Count);

public record FeedbackSummaryDto(int Labeled, int Goal, int Exact, int WithinOne, int ModelHigher, int ModelLower, IReadOnlyList<LevelPairCount> Pairs);

public record ReasonStat(string Reason, int Decisions, int Lowered, int Kept, int Raised, int Blocked);

public record ModerationSummaryDto(int Decisions, int Kept, int Lowered, int Raised, int Blocked, IReadOnlyList<ReasonStat> Reasons);

public record AllowedWordStat(string Word, int Stories);

public record WeekStat(string Week, int Checked, int Above, double? MeanScore);

public record MlTrainingDto(
    FeedbackSummaryDto Feedback,
    ModerationSummaryDto Moderation,
    IReadOnlyList<AllowedWordStat> AllowedWords,
    IReadOnlyList<WeekStat> Weeks,
    int ReviewCandidates);

public record ReviewLineDto(
    Guid Id,
    Guid StoryId,
    string StoryTitle,
    CefrLevel StoryLevel,
    string SceneTitle,
    string Speaker,
    string Text,
    CefrLevel? Level,
    double? Score,
    double Margin,
    CefrLevel? CorrectLevel);

public record LevelFeedbackRequest(CefrLevel? Level);

[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin/ml-stats")]
public class AdminTrainingController(FabulaDbContext db, MlClient ml) : ControllerBase
{
    public const int FeedbackGoal = 100;
    private const int Weeks = 8;
    private const double UncertainMargin = 0.15;

    private record RatedLine(Guid Id, Guid StoryId, string Speaker, CefrLevel? Level, double? Score, DateTime? CheckedAt);

    [HttpGet("training")]
    public async Task<ActionResult<MlTrainingDto>> Training(CancellationToken cancellationToken)
    {
        var feedback = await db.LevelFeedback.AsNoTracking().ToListAsync(cancellationToken);
        var feedbackSummary = new FeedbackSummaryDto(
            feedback.Count,
            FeedbackGoal,
            feedback.Count(f => f.ModelLevel == f.CorrectLevel),
            feedback.Count(f => f.ModelLevel is { } model && Math.Abs((int)model - (int)f.CorrectLevel) <= 1),
            feedback.Count(f => f.ModelLevel is { } model && model > f.CorrectLevel),
            feedback.Count(f => f.ModelLevel is { } model && model < f.CorrectLevel),
            feedback.GroupBy(f => new { f.ModelLevel, f.CorrectLevel })
                .Select(g => new LevelPairCount(g.Key.ModelLevel, g.Key.CorrectLevel, g.Count()))
                .OrderByDescending(p => p.Count)
                .ToList());

        var decisions = await db.ContentDecisions.AsNoTracking().ToListAsync(cancellationToken);
        static int Kind(ContentDecision d) => d.Blocked ? 3 : d.Age < d.ModelAge ? 1 : d.Age > d.ModelAge ? 2 : 0;
        var reasons = decisions
            .SelectMany(d => (d.ModelReasons.Count == 0 ? ["без причини"] : d.ModelReasons).Select(reason => (reason, kind: Kind(d))))
            .GroupBy(x => x.reason)
            .Select(g => new ReasonStat(g.Key, g.Count(), g.Count(x => x.kind == 1), g.Count(x => x.kind == 0), g.Count(x => x.kind == 2), g.Count(x => x.kind == 3)))
            .OrderByDescending(r => r.Decisions)
            .Take(15)
            .ToList();
        var moderationSummary = new ModerationSummaryDto(
            decisions.Count,
            decisions.Count(d => Kind(d) == 0),
            decisions.Count(d => Kind(d) == 1),
            decisions.Count(d => Kind(d) == 2),
            decisions.Count(d => Kind(d) == 3),
            reasons);

        var allowed = (await db.Stories.AsNoTracking().Select(s => s.AllowedWords).ToListAsync(cancellationToken))
            .SelectMany(words => words.Select(w => w.Trim().ToLowerInvariant()).Distinct())
            .Where(w => w.Length > 0)
            .GroupBy(w => w)
            .Select(g => new AllowedWordStat(g.Key, g.Count()))
            .OrderByDescending(w => w.Stories)
            .ThenBy(w => w.Word)
            .Take(20)
            .ToList();

        var lines = await RatedLinesAsync(cancellationToken);
        var storyLevels = await db.Stories.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Level, cancellationToken);
        var weekStart = StartOfWeek(DateTime.UtcNow.Date).AddDays(-7 * (Weeks - 1));
        var weeks = Enumerable.Range(0, Weeks).Select(offset =>
        {
            var from = weekStart.AddDays(7 * offset);
            var inWeek = lines.Where(l => l.CheckedAt >= from && l.CheckedAt < from.AddDays(7) && l.Level != null).ToList();
            return new WeekStat(
                from.ToString("yyyy-MM-dd"),
                inWeek.Count,
                inWeek.Count(l => storyLevels.TryGetValue(l.StoryId, out var level) && l.Level > level),
                inWeek.Count == 0 ? null : Math.Round(inWeek.Average(l => l.Score ?? 0), 2));
        }).ToList();

        var calibration = await ml.CalibrationAsync(cancellationToken);
        var labeled = feedback.Select(f => f.LineId).ToHashSet();
        var candidates = calibration is null
            ? 0
            : lines.Count(l => l.Score is { } score && !labeled.Contains(l.Id) && Margin(calibration, score, l.Speaker.Length == 0) <= UncertainMargin);

        return Ok(new MlTrainingDto(feedbackSummary, moderationSummary, allowed, weeks, candidates));
    }

    [HttpGet("review")]
    public async Task<ActionResult<IReadOnlyList<ReviewLineDto>>> Review([FromQuery] bool labeled, CancellationToken cancellationToken)
    {
        var feedback = await db.LevelFeedback.AsNoTracking().ToDictionaryAsync(f => f.LineId, f => f.CorrectLevel, cancellationToken);
        var rows = await db.Lines.AsNoTracking()
            .Where(l => l.Kind == LineKind.Speech && l.Level != null && l.LevelScore != null)
            .Join(db.Scenes, l => l.SceneId, s => s.Id, (l, s) => new { Line = l, Scene = s })
            .Join(db.Stories, x => x.Scene.StoryId, s => s.Id, (x, s) => new { x.Line, x.Scene, Story = s })
            .Select(x => new { x.Line.Id, StoryId = x.Story.Id, x.Story.Title, StoryLevel = x.Story.Level, SceneTitle = x.Scene.Title, x.Line.Speaker, x.Line.Text, x.Line.Level, x.Line.LevelScore })
            .ToListAsync(cancellationToken);
        if (labeled)
        {
            return Ok(rows.Where(r => feedback.ContainsKey(r.Id))
                .Select(r => new ReviewLineDto(r.Id, r.StoryId, r.Title, r.StoryLevel, r.SceneTitle, r.Speaker, r.Text, r.Level, r.LevelScore, 0, feedback[r.Id]))
                .OrderBy(r => r.StoryTitle)
                .ToList());
        }

        var calibration = await ml.CalibrationAsync(cancellationToken);
        if (calibration is null)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, detail: "ML-сервіс не відповідає, межі рівнів невідомі.");
        }

        return Ok(rows.Where(r => !feedback.ContainsKey(r.Id))
            .Select(r => new ReviewLineDto(r.Id, r.StoryId, r.Title, r.StoryLevel, r.SceneTitle, r.Speaker, r.Text, r.Level, r.LevelScore,
                Math.Round(Margin(calibration, r.LevelScore!.Value, r.Speaker.Length == 0), 3), null))
            .OrderBy(r => r.Margin)
            .Take(30)
            .ToList());
    }

    [HttpPut("lines/{lineId:guid}/level")]
    public async Task<IActionResult> SetLevel(Guid lineId, LevelFeedbackRequest request, CancellationToken cancellationToken)
    {
        var existing = await db.LevelFeedback.SingleOrDefaultAsync(f => f.LineId == lineId, cancellationToken);
        if (request.Level is null)
        {
            if (existing is not null)
            {
                db.LevelFeedback.Remove(existing);
                await db.SaveChangesAsync(cancellationToken);
            }

            return NoContent();
        }

        var line = await db.Lines.AsNoTracking()
            .Where(l => l.Id == lineId && l.Kind == LineKind.Speech)
            .Join(db.Scenes, l => l.SceneId, s => s.Id, (l, s) => new { Line = l, s.StoryId })
            .Join(db.Stories, x => x.StoryId, s => s.Id, (x, s) => new { x.Line, Story = s })
            .SingleOrDefaultAsync(cancellationToken);
        if (line is null)
        {
            return NotFound();
        }

        if (existing is null)
        {
            existing = new LevelFeedback { LineId = lineId, StoryId = line.Story.Id, Text = line.Line.Text };
            db.LevelFeedback.Add(existing);
        }

        existing.Text = line.Line.Text.Length > 1200 ? line.Line.Text[..1200] : line.Line.Text;
        existing.Narration = line.Line.Speaker.Length == 0;
        existing.StoryLevel = line.Story.Level;
        existing.ModelLevel = line.Line.Level;
        existing.ModelScore = line.Line.LevelScore;
        existing.ModelName = await ml.ModelNameAsync(cancellationToken);
        existing.CorrectLevel = request.Level.Value;
        existing.ReviewerId = User.UserId();
        existing.CreatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("export/levels.csv")]
    public async Task<IActionResult> ExportLevels(CancellationToken cancellationToken)
    {
        var rows = await db.LevelFeedback.AsNoTracking().OrderBy(f => f.CreatedAt).ToListAsync(cancellationToken);
        var csv = new StringBuilder("text,scale,story_level,model_level,model_score,model,correct_level,created_at\n");
        foreach (var row in rows)
        {
            csv.AppendJoin(',', Cell(row.Text), row.Narration ? "narration" : "dialogue", row.StoryLevel, row.ModelLevel?.ToString() ?? "",
                row.ModelScore?.ToString("0.###", CultureInfo.InvariantCulture) ?? "", Cell(row.ModelName ?? ""), row.CorrectLevel,
                row.CreatedAt.ToString("o", CultureInfo.InvariantCulture));
            csv.Append('\n');
        }

        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv", "fabula_level_labels.csv");
    }

    [HttpGet("export/moderation.csv")]
    public async Task<IActionResult> ExportModeration(CancellationToken cancellationToken)
    {
        var rows = await db.ContentDecisions.AsNoTracking().OrderBy(d => d.DecidedAt).ToListAsync(cancellationToken);
        var csv = new StringBuilder("kind,content,model_age,model_verdict,model_reasons,admin_age,admin_blocked,decided_at\n");
        foreach (var row in rows)
        {
            csv.AppendJoin(',', row.IsImage ? "image" : "text", row.IsImage ? "" : Cell(row.Content), row.ModelAge, row.ModelVerdict,
                Cell(string.Join("; ", row.ModelReasons)), row.Age, row.Blocked ? "1" : "0", row.DecidedAt.ToString("o", CultureInfo.InvariantCulture));
            csv.Append('\n');
        }

        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv", "fabula_moderation_decisions.csv");
    }

    private Task<List<RatedLine>> RatedLinesAsync(CancellationToken cancellationToken) =>
        db.Lines.AsNoTracking()
            .Where(l => l.Kind == LineKind.Speech)
            .Join(db.Scenes, l => l.SceneId, s => s.Id, (l, s) => new RatedLine(l.Id, s.StoryId, l.Speaker, l.Level, l.LevelScore, l.LevelCheckedAt))
            .ToListAsync(cancellationToken);

    public static double Margin(System.Text.Json.Nodes.JsonNode calibration, double score, bool narration)
    {
        var edges = calibration["scales"]?[narration ? "narration" : "dialogue"]?["edges"]?.AsArray()
            .Select(edge => edge!.GetValue<double>())
            .ToList();
        return edges is null || edges.Count == 0 ? double.MaxValue : edges.Min(edge => Math.Abs(score - edge));
    }

    private static string Cell(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) < 0 ? value : $"\"{value.Replace("\"", "\"\"")}\"";

    private static DateTime StartOfWeek(DateTime day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
