using Fabula.Api.Data;
using Fabula.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Placement;

public record LearningSettings(int RetestAfterStories);

public static class LevelCheck
{
    public static Task<int> StoriesSinceTestAsync(FabulaDbContext db, Guid userId, DateTime? since, CancellationToken cancellationToken)
    {
        var from = since ?? DateTime.MinValue;
        return db.GameSessions
            .Where(g => g.UserId == userId && g.Completed && g.FinishedAt != null && g.FinishedAt > from)
            .Join(db.Stories, g => g.StoryId, s => s.Id, (g, s) => new { g.StoryId, s.AuthorId })
            .Where(x => x.AuthorId != userId)
            .Select(x => x.StoryId)
            .Distinct()
            .CountAsync(cancellationToken);
    }

    public static bool Due(User user, int storiesSince, LearningSettings settings) =>
        user.Role == UserRole.Student && user.Level is not null && settings.RetestAfterStories > 0 && storiesSince >= settings.RetestAfterStories;
}
