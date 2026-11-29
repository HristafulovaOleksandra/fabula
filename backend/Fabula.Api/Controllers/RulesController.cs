using Fabula.Api.Auth;
using Fabula.Api.Contracts;
using Fabula.Api.Data;
using Fabula.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/rules")]
public class RulesController(FabulaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserRuleDto>>> Mine(CancellationToken cancellationToken)
    {
        var userId = User.UserId();
        var rules = await db.UserRules.AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.SavedAt)
            .ToListAsync(cancellationToken);
        var storyIds = rules.Where(r => r.SourceStoryId != null).Select(r => r.SourceStoryId!.Value).Distinct().ToList();
        var titles = await db.Stories.AsNoTracking()
            .Where(s => storyIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Title, cancellationToken);
        return Ok(rules.Select(r => ToDto(r, r.SourceStoryId is { } id ? titles.GetValueOrDefault(id) : null)).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<UserRuleDto>> Save(SaveRuleRequest request, CancellationToken cancellationToken)
    {
        if (User.IsAdmin())
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, detail: "В адміністратора немає словника.");
        }

        var userId = User.UserId();
        var title = request.Title.Trim();
        var rule = await db.UserRules.SingleOrDefaultAsync(r => r.UserId == userId && r.Title == title, cancellationToken);
        if (rule is null)
        {
            rule = new UserRule { UserId = userId, Title = title, Text = "" };
            db.UserRules.Add(rule);
        }

        rule.Text = request.Text.Trim();
        rule.Example = request.Example?.Trim() ?? "";
        rule.Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
        rule.TitleUk = string.IsNullOrWhiteSpace(request.TitleUk) ? null : request.TitleUk.Trim();
        rule.TextUk = string.IsNullOrWhiteSpace(request.TextUk) ? null : request.TextUk.Trim();
        rule.SourceStoryId = request.StoryId;
        rule.SavedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var storyTitle = request.StoryId is { } storyId
            ? await db.Stories.Where(s => s.Id == storyId).Select(s => s.Title).SingleOrDefaultAsync(cancellationToken)
            : null;
        return Ok(ToDto(rule, storyTitle));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.UserId();
        var deleted = await db.UserRules.Where(r => r.Id == id && r.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? NotFound() : NoContent();
    }

    private static UserRuleDto ToDto(UserRule rule, string? storyTitle) =>
        new(rule.Id, rule.Code, rule.Title, rule.Text, rule.Example, rule.TitleUk, rule.TextUk, storyTitle, rule.SavedAt);
}
