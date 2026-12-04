using DuoLINQo.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DuoLINQo.Api.Services;

public sealed record ProgressSummary(int SolvedCards, int ReviewedCodeCards, int ObjectiveAttempts, int CompletedSessions);

public static class ProgressReader
{
    public static async Task<ProgressSummary> ReadAsync(AppDbContext db, string userId, CancellationToken cancellationToken = default)
    {
        var attempts = db.PracticeAttempts.Where(attempt => attempt.UserId == userId);
        var solved = await attempts.Where(attempt => attempt.Outcome == "correct")
            .Select(attempt => attempt.QuestionId).Distinct().CountAsync(cancellationToken);
        var reviewed = await attempts.Where(attempt => attempt.Outcome == "open-response" && attempt.ReviewedAt != null)
            .Select(attempt => attempt.QuestionId).Distinct().CountAsync(cancellationToken);
        var objectiveAttempts = await attempts.CountAsync(attempt => attempt.QuestionType != "write-method", cancellationToken);
        var completedSessions = await db.PracticeSessions.Where(session => session.UserId == userId && session.CompletedAt != null)
            .CountAsync(cancellationToken);
        return new ProgressSummary(solved, reviewed, objectiveAttempts, completedSessions);
    }
}
