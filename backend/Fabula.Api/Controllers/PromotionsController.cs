using Fabula.Api.Auth;
using Fabula.Api.Contracts;
using Fabula.Api.Data;
using Fabula.Api.Economy;
using Fabula.Api.Entities;
using Fabula.Api.Moderation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

[ApiController]
[Route("api")]
public class PromotionsController(FabulaDbContext db, WalletService wallet, EconomySettings economy) : ControllerBase
{
    [HttpGet("promotions")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<StorySummaryDto>>> Active(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var allowed = await db.ViewerAllowedAsync(User, cancellationToken);
        var promoted = await db.StoryPromotions.AsNoTracking()
            .Where(p => p.EndsAt > now)
            .OrderBy(p => p.StartsAt)
            .Select(p => p.StoryId)
            .ToListAsync(cancellationToken);
        var stories = await db.Stories.AsNoTracking()
            .Include(s => s.Author).Include(s => s.Tags).Include(s => s.Scenes)
            .Where(s => promoted.Contains(s.Id) && s.Status == StoryStatus.Published && s.Visibility == StoryVisibility.Public
                        && AgePolicy.Upto(allowed).Contains(s.AgeRating))
            .AsSplitQuery()
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        return Ok(promoted.Distinct().Where(stories.ContainsKey).Select(id => stories[id].ToSummary()).ToList());
    }

    [HttpGet("promotions/mine")]
    [Authorize(Policy = Policies.CanAuthor)]
    public async Task<ActionResult<MyPromotionsDto>> Mine(CancellationToken cancellationToken)
    {
        var userId = User.UserId();
        var now = DateTime.UtcNow;
        var balance = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.CrystalBalance).SingleAsync(cancellationToken);
        var active = await db.StoryPromotions.AsNoTracking()
            .Where(p => p.EndsAt > now)
            .Select(p => new { p.StoryId, p.EndsAt, Mine = p.Story!.AuthorId == userId })
            .ToListAsync(cancellationToken);
        var freeSlots = Math.Max(0, economy.PromotionSlots - active.Count);
        return Ok(new MyPromotionsDto(
            economy.PromotionPrice,
            economy.PromotionDays,
            freeSlots,
            freeSlots > 0 ? null : active.Min(p => p.EndsAt),
            balance,
            active.Where(p => p.Mine).GroupBy(p => p.StoryId).Select(g => new ActivePromotionDto(g.Key, g.Max(p => p.EndsAt))).ToList()));
    }

    [HttpGet("stories/{storyId:guid}/promotion")]
    [Authorize(Policy = Policies.CanAuthor)]
    public async Task<ActionResult<PromotionStatusDto>> Status(Guid storyId, CancellationToken cancellationToken)
    {
        var story = await db.Stories.AsNoTracking().SingleOrDefaultAsync(s => s.Id == storyId && s.AuthorId == User.UserId(), cancellationToken);
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == User.UserId(), cancellationToken);
        return story is null ? NotFound() : Ok(await DescribeAsync(story, user.CrystalBalance, cancellationToken));
    }

    [HttpPost("stories/{storyId:guid}/promotion")]
    [Authorize(Policy = Policies.CanAuthor)]
    public async Task<ActionResult<PromotionStatusDto>> Promote(Guid storyId, CancellationToken cancellationToken)
    {
        var story = await db.Stories.AsNoTracking().SingleOrDefaultAsync(s => s.Id == storyId && s.AuthorId == User.UserId(), cancellationToken);
        if (story is null)
        {
            return NotFound();
        }

        var user = await db.Users.SingleAsync(u => u.Id == User.UserId(), cancellationToken);
        var status = await DescribeAsync(story, user.CrystalBalance, cancellationToken);
        if (status.Blocker is not null)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, detail: status.Blocker);
        }

        wallet.Add(user, -economy.PromotionPrice, TransactionReason.Promotion, story.Id);
        var now = DateTime.UtcNow;
        db.StoryPromotions.Add(new StoryPromotion { StoryId = story.Id, StartsAt = now, EndsAt = now.AddDays(economy.PromotionDays) });
        await db.SaveChangesAsync(cancellationToken);
        return Ok(await DescribeAsync(story, user.CrystalBalance, cancellationToken));
    }

    private async Task<PromotionStatusDto> DescribeAsync(Story story, int balance, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var active = await db.StoryPromotions.AsNoTracking()
            .Where(p => p.EndsAt > now)
            .Select(p => new { p.StoryId, p.EndsAt })
            .ToListAsync(cancellationToken);
        var own = active.Where(p => p.StoryId == story.Id).Select(p => (DateTime?)p.EndsAt).Max();
        var freeSlots = Math.Max(0, economy.PromotionSlots - active.Count);
        var nextSlot = freeSlots > 0 ? null : active.Select(p => (DateTime?)p.EndsAt).Min();
        var blocker = own is not null ? "Історія вже просувається."
            : story.Status != StoryStatus.Published ? "Просувати можна лише опубліковану історію."
            : story.Visibility != StoryVisibility.Public ? "Приватну історію не можна просувати."
            : freeSlots == 0 ? "Усі місця в блоці «Варто прочитати» зайняті."
            : balance < economy.PromotionPrice ? WalletService.NotEnough(economy.PromotionPrice, balance)
            : null;
        return new PromotionStatusDto(own is not null, own, economy.PromotionPrice, economy.PromotionDays, freeSlots, nextSlot, balance, blocker);
    }
}
