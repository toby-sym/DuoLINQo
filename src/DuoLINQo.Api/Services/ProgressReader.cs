using DuoLINQo.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DuoLINQo.Api.Services;

public sealed record ProgressSummary(int CardsAttempted, int ReviewedCodeCards, int CompletedSessions);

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
}
