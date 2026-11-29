using Fabula.Api.Auth;
using Fabula.Api.Contracts;
using Fabula.Api.Data;
using Fabula.Api.Entities;
using Fabula.Api.Moderation;
using Fabula.Api.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin/library")]
public class AdminLibraryController(FabulaDbContext db, ImageStorage storage, StoryModeration moderation) : ControllerBase
{
    private const int MaxStates = 16;

    [HttpGet]
    public async Task<ActionResult<LibraryAdminDto>> Get(CancellationToken cancellationToken)
    {
        var backgrounds = await db.Backgrounds.AsNoTracking()
            .Where(b => b.OwnerId == null && !b.Archived)
            .Select(b => new { b.Id, b.Name, b.ImagePath, b.Category, Used = db.Scenes.Count(s => s.BackgroundId == b.Id) })
            .ToListAsync(cancellationToken);
        var characters = await db.LibraryCharacters.AsNoTracking().Include(c => c.States).ToListAsync(cancellationToken);
        var characterPaths = characters.SelectMany(c => c.States).Select(s => s.ImagePath).ToList();
        var usedPaths = await db.StoryCharacterStates.AsNoTracking()
            .Where(s => s.ImagePath != null && characterPaths.Contains(s.ImagePath))
            .Select(s => new { s.ImagePath, s.StoryCharacterId })
            .ToListAsync(cancellationToken);
        var storyByCharacter = await db.StoryCharacters.AsNoTracking()
            .Where(c => usedPaths.Select(u => u.StoryCharacterId).Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.StoryId, cancellationToken);

        var categories = backgrounds.Select(b => b.Category).Concat(characters.Select(c => c.Category))
            .Select(c => c ?? Library.NoCategory).Append(Library.NoCategory)
            .Distinct().OrderBy(c => c == Library.NoCategory).ThenBy(c => c).ToList();

        return Ok(new LibraryAdminDto(
            backgrounds.OrderBy(b => b.Category).ThenBy(b => b.Name)
                .Select(b => new LibraryBackgroundAdminDto(b.Id, b.Name, b.ImagePath, b.Category ?? Library.NoCategory, b.Used)).ToList(),
            characters.OrderBy(c => c.Category).ThenBy(c => c.Name)
                .Select(c =>
                {
                    var paths = c.States.Select(s => s.ImagePath).ToHashSet();
                    var stories = usedPaths.Where(u => paths.Contains(u.ImagePath!)).Select(u => storyByCharacter[u.StoryCharacterId]).Distinct().Count();
                    return new LibraryCharacterAdminDto(c.Id, c.Name, c.Category ?? Library.NoCategory, c.ToDto().States, stories);
                }).ToList(),
            categories));
    }

    [HttpPost("backgrounds")]
    [RequestSizeLimit(ImageStorage.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<BackgroundDto>> AddBackground(
        [FromForm] string name, [FromForm] string? category, IFormFile file, CancellationToken cancellationToken)
    {
        var problem = ValidateItem(name, category);
        if (problem is not null)
        {
            return problem;
        }

        try
        {
            var background = new Background
            {
                Name = name.Trim(),
                Category = NormalizeCategory(category),
                ImagePath = await SaveCheckedAsync(file, Library.BackgroundsFolder, cancellationToken),
                CreatedAt = DateTime.UtcNow
            };
            db.Backgrounds.Add(background);
            await db.SaveChangesAsync(cancellationToken);
            return Ok(background.ToDto());
        }
        catch (ImageRejectedException exception)
        {
            return ValidationProblem(exception.Message);
        }
    }

    [HttpPut("backgrounds/{id:guid}")]
    public async Task<IActionResult> UpdateBackground(Guid id, LibraryItemUpdateRequest request, CancellationToken cancellationToken)
    {
        var background = await db.Backgrounds.SingleOrDefaultAsync(b => b.Id == id && b.OwnerId == null && !b.Archived, cancellationToken);
        if (background is null)
        {
            return NotFound();
        }

        var problem = ValidateItem(request.Name, request.Category);
        if (problem is not null)
        {
            return problem;
        }

        background.Name = request.Name.Trim();
        background.Category = NormalizeCategory(request.Category);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("backgrounds/{id:guid}")]
    public async Task<IActionResult> DeleteBackground(Guid id, CancellationToken cancellationToken)
    {
        var background = await db.Backgrounds.SingleOrDefaultAsync(b => b.Id == id && b.OwnerId == null && !b.Archived, cancellationToken);
        if (background is null)
        {
            return NotFound();
        }

        if (await db.Scenes.AnyAsync(s => s.BackgroundId == id, cancellationToken))
        {
            background.Archived = true;
            await db.SaveChangesAsync(cancellationToken);
            return NoContent();
        }

        db.Backgrounds.Remove(background);
        await db.SaveChangesAsync(cancellationToken);
        storage.DeleteIfOwned(background.ImagePath);
        return NoContent();
    }

    [HttpPost("characters")]
    [RequestSizeLimit(ImageStorage.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<LibraryCharacterDto>> AddCharacter(
        [FromForm] string name, [FromForm] string? category, IFormFile file, CancellationToken cancellationToken)
    {
        var problem = ValidateItem(name, category, 60);
        if (problem is not null)
        {
            return problem;
        }

        try
        {
            var character = new LibraryCharacter
            {
                Name = name.Trim(),
                Category = NormalizeCategory(category),
                CreatedAt = DateTime.UtcNow,
                States =
                [
                    new LibraryCharacterState
                    {
                        Key = Emotions.Neutral,
                        ImagePath = await SaveCheckedAsync(file, Library.CharactersFolder, cancellationToken)
                    }
                ]
            };
            db.LibraryCharacters.Add(character);
            await db.SaveChangesAsync(cancellationToken);
            return Ok(character.ToDto());
        }
        catch (ImageRejectedException exception)
        {
            return ValidationProblem(exception.Message);
        }
    }

    [HttpPut("characters/{id:guid}")]
    public async Task<IActionResult> UpdateCharacter(Guid id, LibraryItemUpdateRequest request, CancellationToken cancellationToken)
    {
        var character = await db.LibraryCharacters.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (character is null)
        {
            return NotFound();
        }

        var problem = ValidateItem(request.Name, request.Category, 60);
        if (problem is not null)
        {
            return problem;
        }

        character.Name = request.Name.Trim();
        character.Category = NormalizeCategory(request.Category);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("characters/{id:guid}/states")]
    [RequestSizeLimit(ImageStorage.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<LibraryCharacterDto>> AddState(
        Guid id, [FromForm] string key, IFormFile file, CancellationToken cancellationToken)
    {
        var character = await db.LibraryCharacters.Include(c => c.States).SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (character is null)
        {
            return NotFound();
        }

        var normalized = string.Join(' ', (key ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (normalized.Length is 0 or > 30)
        {
            return ValidationProblem("Назва стану має містити від 1 до 30 символів.");
        }

        var existing = character.States.SingleOrDefault(s => string.Equals(s.Key, normalized, StringComparison.OrdinalIgnoreCase));
        if (existing is null && character.States.Count >= MaxStates)
        {
            return ValidationProblem($"У персонажа може бути до {MaxStates} станів.");
        }

        try
        {
            var path = await SaveCheckedAsync(file, Library.CharactersFolder, cancellationToken);
            if (existing is null)
            {
                character.States.Add(new LibraryCharacterState
                {
                    Key = normalized,
                    ImagePath = path,
                    Order = character.States.Count == 0 ? 0 : character.States.Max(s => s.Order) + 1
                });
            }
            else
            {
                var previous = existing.ImagePath;
                existing.ImagePath = path;
                await db.SaveChangesAsync(cancellationToken);
                await DeleteUnusedAsync([previous], cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            return Ok(character.ToDto());
        }
        catch (ImageRejectedException exception)
        {
            return ValidationProblem(exception.Message);
        }
    }

    [HttpDelete("characters/{id:guid}/states/{stateId:guid}")]
    public async Task<ActionResult<LibraryCharacterDto>> DeleteState(Guid id, Guid stateId, CancellationToken cancellationToken)
    {
        var character = await db.LibraryCharacters.Include(c => c.States).SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        var state = character?.States.SingleOrDefault(s => s.Id == stateId);
        if (character is null || state is null)
        {
            return NotFound();
        }

        if (character.States.Count == 1)
        {
            return ValidationProblem("У персонажа має лишитися хоча б один стан.");
        }

        character.States.Remove(state);
        db.LibraryCharacterStates.Remove(state);
        await db.SaveChangesAsync(cancellationToken);
        await DeleteUnusedAsync([state.ImagePath], cancellationToken);
        return Ok(character.ToDto());
    }

    [HttpDelete("characters/{id:guid}")]
    public async Task<IActionResult> DeleteCharacter(Guid id, CancellationToken cancellationToken)
    {
        var character = await db.LibraryCharacters.Include(c => c.States).SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (character is null)
        {
            return NotFound();
        }

        var paths = character.States.Select(s => s.ImagePath).ToList();
        db.LibraryCharacters.Remove(character);
        await db.SaveChangesAsync(cancellationToken);
        await DeleteUnusedAsync(paths, cancellationToken);
        return NoContent();
    }

    private async Task<string> SaveCheckedAsync(IFormFile file, string folder, CancellationToken cancellationToken)
    {
        var path = await storage.SaveAsync(file, folder, cancellationToken);
        var check = await moderation.CheckImageAsync(path, cancellationToken);
        if (check is not null && check.Verdict == ModerationVerdict.Ok && check.Age == AgeRating.All)
        {
            return path;
        }

        storage.DeleteIfOwned(path);
        throw new ImageRejectedException(check is null
            ? "Сервіс перевірки зображень недоступний. Спробуй пізніше."
            : "Картинка не пройшла автоматичну перевірку: у бібліотеці можуть бути лише зображення для будь-якого віку (6+).");
    }

    private async Task DeleteUnusedAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        var used = await db.StoryCharacterStates.AsNoTracking()
            .Where(s => s.ImagePath != null && paths.Contains(s.ImagePath))
            .Select(s => s.ImagePath!)
            .Concat(db.LibraryCharacterStates.AsNoTracking().Where(s => paths.Contains(s.ImagePath)).Select(s => s.ImagePath))
            .ToListAsync(cancellationToken);
        foreach (var path in paths.Except(used))
        {
            storage.DeleteIfOwned(path);
        }
    }

    private static string? NormalizeCategory(string? category)
    {
        var trimmed = string.Join(' ', (category ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return trimmed.Length == 0 || string.Equals(trimmed, Library.NoCategory, StringComparison.OrdinalIgnoreCase) ? null : trimmed;
    }

    private ActionResult? ValidateItem(string? name, string? category, int maxName = 80)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > maxName)
        {
            return ValidationProblem($"Назва має містити від 1 до {maxName} символів.");
        }

        return (category?.Trim().Length ?? 0) > Library.MaxCategoryLength
            ? ValidationProblem($"Категорія може мати до {Library.MaxCategoryLength} символів.")
            : null;
    }
}
