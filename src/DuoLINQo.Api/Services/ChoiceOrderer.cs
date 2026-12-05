using System.Security.Cryptography;
using System.Text;
using DuoLINQo.Api.QuestionBank;

namespace DuoLINQo.Api.Services;

public static class ChoiceOrderer
{
    public static IReadOnlyList<QuestionOption> ForSession(PracticeQuestion question, Guid sessionId)
    {
        var sessionKey = sessionId.ToString("N");
        return question.Options
            .OrderBy(option => Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes($"{sessionKey}\0{question.Id}\0{option.Id}"))), StringComparer.Ordinal)
            .ThenBy(option => option.Id, StringComparer.Ordinal)
            .ToArray();
    }
}
