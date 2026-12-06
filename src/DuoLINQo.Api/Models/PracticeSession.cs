namespace DuoLINQo.Api.Models;

public sealed class PracticeSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public string BankVersion { get; set; } = "";
    public string Difficulty { get; set; } = "mixed";
    public string TopicIdsJson { get; set; } = "[]";
    public int CurrentPosition { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public List<SessionQuestion> Questions { get; set; } = [];
    public List<PracticeAttempt> Attempts { get; set; } = [];
}

public sealed class SessionQuestion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SessionId { get; set; }
    public PracticeSession Session { get; set; } = null!;
    public string QuestionId { get; set; } = "";
    public string? QuestionSnapshotJson { get; set; }
    public int Position { get; set; }
    public int HintsUsed { get; set; }
    public string? CodeDraft { get; set; }
}

public sealed class PracticeAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SessionId { get; set; }
    public PracticeSession Session { get; set; } = null!;
    public string UserId { get; set; } = "";
    public string QuestionId { get; set; } = "";
    public string? QuestionSnapshotJson { get; set; }
    public string QuestionType { get; set; } = "";
    public string Outcome { get; set; } = "";
    public bool? IsCorrect { get; set; }
    public string? SubmittedOptionId { get; set; }
    public string? Submission { get; set; }
    public int HintsUsed { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}
