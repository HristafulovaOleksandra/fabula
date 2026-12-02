namespace Fabula.Api.Entities;

public class ContentDecision
{
    public Guid Id { get; set; }
    public Guid StoryId { get; set; }
    public required string Content { get; set; }
    public required string ContentHash { get; set; }
    public bool IsImage { get; set; }
    public string Location { get; set; } = "";
    public AgeRating ModelAge { get; set; }
    public ModerationVerdict ModelVerdict { get; set; }
    public List<string> ModelReasons { get; set; } = [];
    public AgeRating Age { get; set; }
    public bool Blocked { get; set; }
    public Guid? ReviewedById { get; set; }
    public DateTime DecidedAt { get; set; }
}

public class LevelFeedback
{
    public Guid Id { get; set; }
    public Guid LineId { get; set; }
    public Guid StoryId { get; set; }
    public required string Text { get; set; }
    public bool Narration { get; set; }
    public CefrLevel StoryLevel { get; set; }
    public CefrLevel? ModelLevel { get; set; }
    public double? ModelScore { get; set; }
    public string? ModelName { get; set; }
    public CefrLevel CorrectLevel { get; set; }
    public Guid? ReviewerId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PlacementResult
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public CefrLevel Level { get; set; }
    public CefrLevel? PreviousLevel { get; set; }
    public int Correct { get; set; }
    public int Total { get; set; }
    public int StoriesBefore { get; set; }
    public DateTime TakenAt { get; set; }
}
