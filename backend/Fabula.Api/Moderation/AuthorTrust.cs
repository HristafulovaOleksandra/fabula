using Fabula.Api.Data;
using Fabula.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Moderation;

public record TrustSettings(
    int WindowDays,
    int TrustedMinPublished,
    int WarnFlags,
    int DangerRejected,
    int DangerFlags,
    double DangerShare,
    int FreshnessBonusDays,
    double RatingBonus);

public enum TrustLevel
{
    Normal,
    Trusted,
    Warning,
    Danger
}

public record AuthorTrustInfo(TrustLevel Level, int Published, int Flags, int Rejected, int Blocked);

public class AuthorTrust(FabulaDbContext db, TrustSettings settings)
{
    public TrustSettings Settings => settings;

    public static TrustLevel Classify(int published, int flags, int rejected, int blocked, TrustSettings settings)
    {
        var share = published + flags == 0 ? 0 : (double)flags / (published + flags);
        if (rejected >= settings.DangerRejected || (flags >= settings.DangerFlags && share >= settings.DangerShare))
        {
            return TrustLevel.Danger;
        }

        if (rejected > 0 || blocked > 0 || flags >= settings.WarnFlags)
        {
            return TrustLevel.Warning;
        }

        return published >= settings.TrustedMinPublished && flags == 0 ? TrustLevel.Trusted : TrustLevel.Normal;
    }

    public async Task<Dictionary<Guid, AuthorTrustInfo>> ForAuthorsAsync(IReadOnlyCollection<Guid> authorIds, CancellationToken cancellationToken)
    {
        var ids = authorIds.Distinct().ToList();
        var since = DateTime.UtcNow.AddDays(-settings.WindowDays);
        var stories = await db.Stories.AsNoTracking()
            .Where(s => ids.Contains(s.AuthorId))
            .Select(s => new { s.Id, s.AuthorId, s.Status })
            .ToListAsync(cancellationToken);
        var storyAuthor = stories.ToDictionary(s => s.Id, s => s.AuthorId);
        var storyIds = storyAuthor.Keys.ToList();
        var tagAuthor = await db.Tags.AsNoTracking()
            .Where(t => t.CreatedById != null && ids.Contains(t.CreatedById.Value))
            .ToDictionaryAsync(t => t.Id, t => t.CreatedById!.Value, cancellationToken);
        var tagIds = tagAuthor.Keys.ToList();
        var items = await db.ModerationItems.AsNoTracking()
            .Where(m => m.CreatedAt >= since
                        && ((m.TargetType == ModerationTarget.Story && storyIds.Contains(m.TargetId))
                            || (m.TagId != null && tagIds.Contains(m.TagId.Value))))
            .Select(m => new { m.TargetType, m.TargetId, m.TagId, m.Status })
            .ToListAsync(cancellationToken);

        Guid? Owner(ModerationTarget type, Guid targetId, int? tagId) =>
            type == ModerationTarget.Story
                ? storyAuthor.TryGetValue(targetId, out var author) ? author : null
                : tagId is { } tag && tagAuthor.TryGetValue(tag, out var creator) ? creator : null;

        var byAuthor = items
            .Select(m => new { Author = Owner(m.TargetType, m.TargetId, m.TagId), m.Status })
            .Where(m => m.Author is not null)
            .GroupBy(m => m.Author!.Value)
            .ToDictionary(g => g.Key, g => (Flags: g.Count(), Rejected: g.Count(m => m.Status == ModerationStatus.Rejected)));

        return ids.ToDictionary(id => id, id =>
        {
            var own = stories.Where(s => s.AuthorId == id).ToList();
            var published = own.Count(s => s.Status == StoryStatus.Published);
            var blocked = own.Count(s => s.Status == StoryStatus.Blocked);
            var (flags, rejected) = byAuthor.GetValueOrDefault(id);
            return new AuthorTrustInfo(Classify(published, flags, rejected, blocked, settings), published, flags, rejected, blocked);
        });
    }

    public async Task<HashSet<Guid>> TrustedAsync(IReadOnlyCollection<Guid> authorIds, CancellationToken cancellationToken) =>
        (await ForAuthorsAsync(authorIds, cancellationToken))
        .Where(pair => pair.Value.Level == TrustLevel.Trusted)
        .Select(pair => pair.Key)
        .ToHashSet();
}
