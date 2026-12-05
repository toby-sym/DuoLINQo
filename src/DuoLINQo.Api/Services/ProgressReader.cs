using DuoLINQo.Api.Data;
using DuoLINQo.Api.QuestionBank;
using Microsoft.EntityFrameworkCore;

namespace DuoLINQo.Api.Services;

public sealed record ProgressSummary(int CardsAttempted, int ReviewedCodeCards, int CompletedSessions);
public sealed record RecentPracticeAttempt(
    Guid Id,
    string QuestionTitle,
    string TopicName,
    string Difficulty,
    string QuestionType,
    string Outcome,
    bool? Correct,
    bool Reviewed,
    string? YourAnswer,
    string Explanation,
    string ReferenceSolution,
    int HintsUsed);

public static class ProgressReader
{
    public static async Task<ProgressSummary> ReadAsync(AppDbContext db, string userId, CancellationToken cancellationToken = default)
    {
        var attempts = db.PracticeAttempts.Where(attempt => attempt.UserId == userId);
        var cardsAttempted = await attempts.Where(attempt => attempt.QuestionType != "write-method")
            .Select(attempt => attempt.QuestionId).Distinct().CountAsync(cancellationToken);
        var reviewed = await attempts.Where(attempt => attempt.Outcome == "open-response" && attempt.ReviewedAt != null)
            .Select(attempt => attempt.QuestionId).Distinct().CountAsync(cancellationToken);
        var completedSessions = await db.PracticeSessions.Where(session => session.UserId == userId && session.CompletedAt != null)
            .CountAsync(cancellationToken);
        return new ProgressSummary(cardsAttempted, reviewed, completedSessions);
    }

    public static async Task<IReadOnlyList<RecentPracticeAttempt>> ReadRecentAsync(
        AppDbContext db,
        string userId,
        QuestionBankDocument bank,
        CancellationToken cancellationToken = default)
    {
        var attempts = await db.PracticeAttempts.Where(attempt => attempt.UserId == userId)
            .OrderByDescending(attempt => attempt.CreatedAt)
            .ThenByDescending(attempt => attempt.Id)
            .Take(5)
            .Select(attempt => new
            {
                attempt.Id,
                attempt.QuestionId,
                attempt.QuestionType,
                attempt.Outcome,
                attempt.IsCorrect,
                attempt.ReviewedAt,
                attempt.SubmittedOptionId,
                attempt.Submission,
                attempt.HintsUsed
            })
            .ToListAsync(cancellationToken);

        return attempts.Select(attempt =>
        {
            var question = bank.Questions.SingleOrDefault(item => item.Id == attempt.QuestionId);
            var topic = question is null ? null : bank.Topics.SingleOrDefault(item => item.Id == question.TopicId);
            var answer = attempt.SubmittedOptionId is null
                ? attempt.Submission
                : question?.Options.FirstOrDefault(option => option.Id == attempt.SubmittedOptionId)?.Text;
            return new RecentPracticeAttempt(
                attempt.Id,
                question?.Title ?? "Archived question",
                topic?.Name ?? "Archived topic",
                question?.Difficulty ?? "",
                attempt.QuestionType,
                attempt.Outcome,
                attempt.IsCorrect,
                attempt.ReviewedAt is not null,
                answer,
                question?.Explanation ?? "This question is no longer in the current bank.",
                question?.ReferenceSolution ?? "",
                attempt.HintsUsed);
        }).ToArray();
    }
}
