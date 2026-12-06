using System.Text.Json;
using DuoLINQo.Api.Models;
using DuoLINQo.Api.QuestionBank;

namespace DuoLINQo.Api.Services;

public static class PracticeQuestionSnapshots
{
    public static string Capture(PracticeQuestion question) =>
        JsonSerializer.Serialize(question, QuestionBankLoader.JsonOptions);

    public static PracticeQuestion Require(SessionQuestion sessionQuestion, QuestionBankDocument bank) =>
        TryResolve(sessionQuestion, sessionQuestion.QuestionId, bank)
        ?? throw new InvalidOperationException($"Question '{sessionQuestion.QuestionId}' is not available.");

    public static PracticeQuestion? TryResolve(string? json, string questionId)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        var snapshot = JsonSerializer.Deserialize<PracticeQuestion>(json, QuestionBankLoader.JsonOptions)
            ?? throw new InvalidDataException("The saved question snapshot is empty.");
        if (!string.Equals(snapshot.Id, questionId, StringComparison.Ordinal))
            throw new InvalidDataException("The saved question snapshot does not match its question ID.");
        return snapshot;
    }

    public static PracticeQuestion? TryResolve(
        SessionQuestion? sessionQuestion,
        string questionId,
        QuestionBankDocument bank) =>
        TryResolve(sessionQuestion?.QuestionSnapshotJson, questionId)
        ?? bank.Questions.SingleOrDefault(question => question.Id == questionId);
}
