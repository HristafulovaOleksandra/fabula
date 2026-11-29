namespace Fabula.Api.Entities;

public class StoryPromotion
{
    public Guid Id { get; set; }
    public Guid StoryId { get; set; }
    public Story? Story { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
}
