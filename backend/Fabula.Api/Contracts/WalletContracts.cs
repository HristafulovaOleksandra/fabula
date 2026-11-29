using Fabula.Api.Economy;
using Fabula.Api.Entities;

namespace Fabula.Api.Contracts;

public record StreakDto(int Current, int Longest, bool PlayedToday, int RescueDays, int RescuePrice);

public enum StreakDayState
{
    Done,
    Rescued,
    Missed,
    Today,
    Future
}

public record StreakDayDto(DateOnly Date, StreakDayState State, bool IsToday);

public record WeeklyGoalDto(int Done, int Target, int Reward, bool Rewarded);

public record WalletDto(
    int Balance,
    StreakDto Streak,
    int DailyGoalReward,
    IReadOnlyList<StreakDayDto> Week,
    WeeklyGoalDto WeeklyGoal,
    int DailyGoalQuizAnswers,
    int QuizAnswersToday);

public record QuizHintRequest(QuizDirection Direction, [System.ComponentModel.DataAnnotations.Required] IReadOnlyList<string> Options);

public record QuizHintDto(IReadOnlyList<string> Removed, int Price, int Balance);

public record ActivePromotionDto(Guid StoryId, DateTime EndsAt);

public record MyPromotionsDto(int Price, int Days, int FreeSlots, DateTime? NextSlotAt, int Balance, IReadOnlyList<ActivePromotionDto> Active);

public record PromotionStatusDto(bool Active, DateTime? EndsAt, int Price, int Days, int FreeSlots, DateTime? NextSlotAt, int Balance, string? Blocker);

public record RecentStoryDto(StorySummaryDto Story, DateTime LastPlayedAt, bool Completed);

public record TransactionDto(Guid Id, int Amount, TransactionReason Reason, string? StoryTitle, DateTime CreatedAt);

public record RescueResultDto(WalletDto Wallet, IReadOnlyList<Reward> Rewards);

public record AssignmentInfoDto(string Teacher, DateOnly? DueDate, string Note, bool Done);

public record StoryAccessDto(int Price, bool Owned, bool Free, bool Completed, int Reward, int Balance, bool CanRate, int? MyRating, AssignmentInfoDto? Assignment);

public record RateStoryRequest([System.ComponentModel.DataAnnotations.Range(1, 5)] int Stars);

public record StoryRatingDto(int Stars, double? Rating, int RatingCount);
