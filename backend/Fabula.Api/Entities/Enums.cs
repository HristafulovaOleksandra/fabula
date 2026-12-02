namespace Fabula.Api.Entities;

public enum UserRole
{
    Student,
    Author,
    Admin
}

public enum CefrLevel
{
    A1,
    A2,
    B1,
    B2,
    C
}

public enum StoryStatus
{
    Draft,
    PendingModeration,
    Published,
    Blocked
}

public enum TagKind
{
    Genre,
    Topic,
    Grammar
}

public enum CharacterPosition
{
    Left,
    Right
}

public enum TransactionReason
{
    StoryCompleted,
    DailyGoal,
    StreakBonus,
    PaidChoice,
    PaidStory,
    StreakFreeze,
    WelcomeBonus,
    AdminAdjustment,
    WeeklyGoal,
    QuizHint,
    StorySale,
    NewReader,
    Promotion
}

public enum ModerationTarget
{
    Story,
    Line,
    Image,
    Tag
}

public enum AgeRating
{
    All,
    Teen,
    Mature
}

public enum StoryVisibility
{
    Public,
    Private
}

public enum ModerationVerdict
{
    Ok,
    Review,
    Blocked
}

public enum ModerationStatus
{
    Pending,
    Approved,
    Rejected,
    Appealed
}

public enum TeachingStatus
{
    Pending,
    Accepted
}

public enum NameVisibility
{
    Private,
    Teachers,
    Public
}

public enum NotificationKind
{
    AssignmentGiven,
    AssignmentCompleted,
    Invitation,
    InvitationAccepted,
    LevelCheck
}

public enum LineKind
{
    Speech,
    Rule
}
