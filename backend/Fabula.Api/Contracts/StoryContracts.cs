using System.ComponentModel.DataAnnotations;
using Fabula.Api.Entities;

namespace Fabula.Api.Contracts;

public record TagDto(int Id, string Name, TagKind Kind, ModerationStatus Status, string? Code = null);

public record CreateTagRequest([Required, MinLength(2), MaxLength(30)] string Name, TagKind Kind);

public record TranslationDto(string Word, IReadOnlyList<string> Translations);

public record AllowedWordRequest([Required, MinLength(1), MaxLength(64)] string Word);

public record StoryWordDto(
    [Required, MaxLength(64)] string Word,
    [Required, MaxLength(128)] string Translation);

public record StorySummaryDto(
    Guid Id,
    string Title,
    string Description,
    string? CoverImagePath,
    double CoverFocusX,
    double CoverFocusY,
    double CoverZoom,
    CefrLevel Level,
    int PriceCrystals,
    StoryStatus Status,
    string AuthorUsername,
    string? AuthorDisplayName,
    IReadOnlyList<TagDto> Tags,
    int SceneCount,
    DateTime UpdatedAt,
    double? Rating,
    int RatingCount,
    AgeRating AgeRating,
    StoryVisibility Visibility);

public record StoryDetailDto(
    Guid Id,
    Guid AuthorId,
    string Title,
    string Description,
    string? CoverImagePath,
    double CoverFocusX,
    double CoverFocusY,
    double CoverZoom,
    CefrLevel Level,
    int PriceCrystals,
    StoryStatus Status,
    Guid? StartSceneId,
    IReadOnlyList<TagDto> Tags,
    IReadOnlyList<StoryWordDto> Words,
    IReadOnlyList<string> AllowedWords,
    IReadOnlyList<StoryCharacterDto> Characters,
    IReadOnlyList<SceneDto> Scenes,
    string AuthorUsername,
    double? Rating,
    int RatingCount,
    AgeRating AgeRating,
    StoryVisibility Visibility,
    string ModerationNote,
    string NarratorVoice);

public record StoryUpsertRequest(
    [Required, MinLength(1), MaxLength(200)] string Title,
    [MaxLength(2000)] string? Description,
    string? CoverImagePath,
    CefrLevel Level,
    [Range(0, 1000)] int PriceCrystals,
    IReadOnlyList<int>? TagIds,
    IReadOnlyList<StoryWordDto>? Words,
    Guid? StartSceneId,
    [Range(0, 100)] double CoverFocusX = 50,
    [Range(0, 100)] double CoverFocusY = 50,
    [Range(1, 3)] double CoverZoom = 1,
    StoryVisibility Visibility = StoryVisibility.Public);

public record CharacterDto(
    CharacterPosition Position,
    Guid StoryCharacterId,
    string? Name = null,
    string? ImagePath = null,
    [MaxLength(30)] string? Emotion = null,
    [Range(-30, 130)] double? X = null,
    [Range(-60, 60)] double? Y = null,
    [Range(0.4, 3)] double? Scale = null,
    bool Flip = false);

public record CharacterStateDto(Guid? Id, [Required, MinLength(1), MaxLength(30)] string Key, string? ImagePath);

public record StoryCharacterDto(Guid Id, string Name, IReadOnlyList<CharacterStateDto> States, string Voice);

public record NarratorVoiceRequest([Required] string Voice);

public record StoryCharacterUpsertRequest(
    [Required, MinLength(1), MaxLength(60)] string Name,
    [MaxLength(16)] IReadOnlyList<CharacterStateDto>? States,
    string? Voice = null);

public record LineDto(
    Guid? Id,
    [MaxLength(60)] string? Speaker,
    [Required, MinLength(1), MaxLength(1000)] string Text,
    CefrLevel? Level = null,
    double? LevelScore = null,
    bool LevelChecked = false,
    IReadOnlyList<string>? GrammarTags = null,
    LineKind Kind = LineKind.Speech,
    [MaxLength(80)] string? RuleTitle = null,
    [MaxLength(300)] string? RuleExample = null,
    [MaxLength(30)] string? RuleCode = null,
    [MaxLength(80)] string? RuleTitleUk = null,
    [MaxLength(1000)] string? RuleTextUk = null);

public record ChoiceDto(
    Guid? Id,
    [Required, MinLength(1), MaxLength(200)] string Text,
    Guid? NextSceneId,
    [Range(0, 1000)] int PriceCrystals,
    bool IsWrong = false);

public record SceneDto(
    Guid Id,
    string Title,
    int Order,
    Guid? BackgroundId,
    string? BackgroundImagePath,
    IReadOnlyList<CharacterDto> Characters,
    IReadOnlyList<LineDto> Lines,
    IReadOnlyList<ChoiceDto> Choices,
    double BackgroundFocusX = 50,
    double BackgroundFocusY = 50,
    double BackgroundZoom = 1);

public record CreateSceneRequest([Required, MinLength(1), MaxLength(120)] string Title);

public record SceneUpsertRequest(
    [Required, MinLength(1), MaxLength(120)] string Title,
    Guid? BackgroundId,
    [MaxLength(2)] IReadOnlyList<CharacterDto> Characters,
    [MaxLength(100)] IReadOnlyList<LineDto> Lines,
    [MaxLength(10)] IReadOnlyList<ChoiceDto> Choices,
    [Range(0, 100)] double BackgroundFocusX = 50,
    [Range(0, 100)] double BackgroundFocusY = 50,
    [Range(1, 3)] double BackgroundZoom = 1);

public record BackgroundDto(Guid Id, string Name, string ImagePath, bool IsLibrary, string? Category);

public record LibraryCharacterDto(Guid Id, string Name, string Category, IReadOnlyList<CharacterStateDto> States);

public record FromLibraryRequest(Guid LibraryCharacterId);

public record LibraryBackgroundAdminDto(Guid Id, string Name, string ImagePath, string Category, int UsedInScenes);

public record LibraryCharacterAdminDto(Guid Id, string Name, string Category, IReadOnlyList<CharacterStateDto> States, int UsedInStories);

public record LibraryAdminDto(IReadOnlyList<LibraryBackgroundAdminDto> Backgrounds, IReadOnlyList<LibraryCharacterAdminDto> Characters, IReadOnlyList<string> Categories);

public record LibraryItemUpdateRequest([Required, MinLength(1), MaxLength(80)] string Name, [MaxLength(40)] string? Category);

public record UploadResponse(string Path);

public record StudioStoryDto(StorySummaryDto Story, int TotalLines, int UncheckedLines, int HardLines);

public record StudioOverviewDto(
    IReadOnlyList<StudioStoryDto> RecentStories,
    int StoryCount,
    int PublishedCount,
    int DraftCount,
    int StudentCount,
    int PendingInvitationCount,
    int FollowerCount);

public record ForYouStoryDto(StorySummaryDto Story, IReadOnlyList<string> Reasons);

public record ForYouDto(CefrLevel? Level, bool LevelFromTest, IReadOnlyList<ForYouStoryDto> Stories);

public record AppealRequest([Required, MinLength(5), MaxLength(1000)] string Message);
