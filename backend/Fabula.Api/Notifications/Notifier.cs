using Fabula.Api.Data;
using Fabula.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Notifications;

public record ChoiceMistake(Guid SceneId, string SceneTitle, string? Speaker, string? Prompt, string Chosen, IReadOnlyList<string> Correct);

public record UnderstandingResult(int Understanding, IReadOnlyList<ChoiceMistake> Mistakes);

public static class Notifier
{
    public static void Notify(FabulaDbContext db, Guid userId, NotificationKind kind, string text, string? link) =>
        db.Notifications.Add(new Notification
        {
            UserId = userId,
            Kind = kind,
            Text = text.Length > 300 ? text[..297] + "…" : text,
            Link = link,
            CreatedAt = DateTime.UtcNow
        });

    public static string MistakesText(UnderstandingResult result) =>
        result.Understanding == 0
            ? ""
            : result.Mistakes.Count == 0
                ? $" без помилок у виборах на розуміння ({result.Understanding} з {result.Understanding})"
                : $", помилок у виборах на розуміння: {result.Mistakes.Count} з {result.Understanding}";

    public static async Task<UnderstandingResult> UnderstandingAsync(
        FabulaDbContext db, IReadOnlyList<Guid> choiceIds, CancellationToken cancellationToken)
    {
        if (choiceIds.Count == 0)
        {
            return new UnderstandingResult(0, []);
        }

        var chosen = await db.Choices.AsNoTracking().Where(c => choiceIds.Contains(c.Id)).ToListAsync(cancellationToken);
        var sceneIds = chosen.Select(c => c.SceneId).Distinct().ToList();
        var scenes = await db.Scenes.AsNoTracking()
            .Where(s => sceneIds.Contains(s.Id))
            .Include(s => s.Choices)
            .Include(s => s.Lines)
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        var byId = chosen.ToDictionary(c => c.Id);
        var understanding = 0;
        var mistakes = new List<ChoiceMistake>();
        foreach (var choiceId in choiceIds)
        {
            if (!byId.TryGetValue(choiceId, out var choice) || !scenes.TryGetValue(choice.SceneId, out var scene))
            {
                continue;
            }

            if (!scene.Choices.Any(c => c.IsWrong))
            {
                continue;
            }

            understanding++;
            if (!choice.IsWrong)
            {
                continue;
            }

            var prompt = scene.Lines.Where(l => l.Kind == LineKind.Speech).OrderBy(l => l.Order).LastOrDefault();
            mistakes.Add(new ChoiceMistake(
                scene.Id,
                scene.Title,
                prompt is null || prompt.Speaker.Length == 0 ? null : prompt.Speaker,
                prompt?.Text,
                choice.Text,
                scene.Choices.Where(c => !c.IsWrong).OrderBy(c => c.Order).Select(c => c.Text).ToList()));
        }

        return new UnderstandingResult(understanding, mistakes);
    }
}
