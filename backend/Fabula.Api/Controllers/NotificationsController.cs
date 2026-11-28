using Fabula.Api.Auth;
using Fabula.Api.Data;
using Fabula.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

public record NotificationDto(Guid Id, NotificationKind Kind, string Text, string? Link, DateTime CreatedAt, bool Read);

public record NotificationListDto(int Unread, IReadOnlyList<NotificationDto> Items);

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController(FabulaDbContext db) : ControllerBase
{
    private const int PageSize = 30;

    [HttpGet]
    public async Task<ActionResult<NotificationListDto>> List(CancellationToken cancellationToken)
    {
        var userId = User.UserId();
        var unread = await db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null, cancellationToken);
        var items = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(PageSize)
            .Select(n => new NotificationDto(n.Id, n.Kind, n.Text, n.Link, n.CreatedAt, n.ReadAt != null))
            .ToListAsync(cancellationToken);
        return new NotificationListDto(unread, items);
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.UserId();
        var updated = await db.Notifications
            .Where(n => n.Id == id && n.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, n => n.ReadAt ?? DateTime.UtcNow), cancellationToken);
        return updated == 0 ? NotFound() : NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken cancellationToken)
    {
        var userId = User.UserId();
        await db.Notifications
            .Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.UtcNow), cancellationToken);
        return NoContent();
    }
}
