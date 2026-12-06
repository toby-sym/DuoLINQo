using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DuoLINQo.Api.Data;
using DuoLINQo.Api.Models;
using DuoLINQo.Api.QuestionBank;
using DuoLINQo.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DuoLINQo.Api.Tests;

public sealed class PracticeFlowTests : IClassFixture<PracticeApiFactory>
{
    private readonly PracticeApiFactory factory;

    public PracticeFlowTests(PracticeApiFactory factory) => this.factory = factory;

    private async Task<Guid> SeedCompletedHistoryAsync(string email, IReadOnlyList<PracticeQuestion> questions)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The test account was not created.");
        var session = new PracticeSession
        {
            UserId = user.Id,
            BankVersion = "test-history",
            Difficulty = questions[0].Difficulty,
            TopicIdsJson = JsonSerializer.Serialize(questions.Select(question => question.TopicId).Distinct().ToArray()),
            CompletedAt = DateTimeOffset.UtcNow
        };

        foreach (var (question, position) in questions.Select((question, position) => (question, position)))
        {
            session.Questions.Add(new SessionQuestion { Session = session, QuestionId = question.Id, Position = position });
            session.Attempts.Add(new PracticeAttempt
            {
                Session = session,
                UserId = user.Id,
                QuestionId = question.Id,
                QuestionType = question.Type,
                Outcome = question.Type == "write-method" ? "open-response" : "incorrect",
                IsCorrect = question.Type == "write-method" ? null : false,
                ReviewedAt = DateTimeOffset.UtcNow
            });
        }

        db.PracticeSessions.Add(session);
        await db.SaveChangesAsync();
        return session.Attempts[0].Id;
    }

    [Fact]
    public async Task PracticeEndpointsRejectAnonymousRequests()
    {
        using var client = factory.CreateClient();

        var progress = await client.GetAsync("/api/progress");
        Assert.Equal(HttpStatusCode.Unauthorized, progress.StatusCode);

        var currentSession = await client.GetAsync("/api/sessions/current");
        Assert.Equal(HttpStatusCode.Unauthorized, currentSession.StatusCode);

        var startSession = await client.PostAsJsonAsync("/api/sessions", new
        {
            topicIds = new[] { "linq" },
            difficulty = "easy"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, startSession.StatusCode);
    }

    [Fact]
    public async Task ResumesAnActiveQuestionFromThePreviousBankVersion()
    {
        var email = $"resume-old-question-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var client = factory.CreateClient();

        var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The test account was not created.");
            var session = new PracticeSession
            {
                UserId = user.Id,
                BankVersion = "1.14.51",
                Difficulty = "medium",
                TopicIdsJson = JsonSerializer.Serialize(new[] { "methods" })
            };
            session.Questions.Add(new SessionQuestion
            {
                Session = session,
                QuestionId = "methods-medium-fill-safe-lookup",
                Position = 0
            });
            db.PracticeSessions.Add(session);
            await db.SaveChangesAsync();
        }

        var resumed = await client.GetAsync("/api/sessions/current");
        Assert.Equal(HttpStatusCode.OK, resumed.StatusCode);
        using var resumedJson = JsonDocument.Parse(await resumed.Content.ReadAsStringAsync());
        var question = resumedJson.RootElement.GetProperty("session").GetProperty("currentQuestion");
        Assert.Equal("methods-medium-fill-safe-lookup", question.GetProperty("id").GetString());
        Assert.Equal("fill-blank", question.GetProperty("type").GetString());
        Assert.Equal("medium", question.GetProperty("difficulty").GetString());
    }

    [Fact]
    public async Task ServesArchivedQuestionFromItsSavedSnapshotForResumeAndReview()
    {
        var email = $"snapshot-resume-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var client = factory.CreateClient();

        var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);

        var savedQuestion = new PracticeQuestion
        {
            Id = "snapshot-only-methods-question",
            TopicId = "methods",
            Difficulty = "medium",
            Type = "fill-blank",
            VariantFamily = "methods-dictionary-try-get",
            Tags = ["methods", "dictionary", "trygetvalue"],
            Title = "Keep the values from the saved question",
            Prompt = "Which lookup reports that FREE exists while returning its stored zero price?",
            Code = "var found = prices.___(\"FREE\", out var price);",
            Options =
            [
                new QuestionOption { Id = "try-get", Text = "TryGetValue" },
                new QuestionOption { Id = "get-default", Text = "GetValueOrDefault" },
                new QuestionOption { Id = "contains", Text = "ContainsKey" }
            ],
            CorrectOptionId = "try-get",
            Hints = ["A zero price can be stored, so the value alone cannot tell you whether the key exists.", "Choose a lookup that reports key presence and assigns the stored value."],
            Explanation = "TryGetValue reports that the key exists and assigns its stored 0m price.",
            ReferenceSolution = "prices.TryGetValue(\"FREE\", out var price)"
        };

        Guid sessionId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The test account was not created.");
            var session = new PracticeSession
            {
                UserId = user.Id,
                BankVersion = "1.14.54",
                Difficulty = "medium",
                TopicIdsJson = JsonSerializer.Serialize(new[] { "methods" })
            };
            sessionId = session.Id;
            session.Questions.Add(new SessionQuestion
            {
                Session = session,
                QuestionId = savedQuestion.Id,
                QuestionSnapshotJson = PracticeQuestionSnapshots.Capture(savedQuestion),
                Position = 0
            });
            db.PracticeSessions.Add(session);
            await db.SaveChangesAsync();
        }

        var resumed = await client.GetAsync("/api/sessions/current");
        Assert.Equal(HttpStatusCode.OK, resumed.StatusCode);
        using (var resumedJson = JsonDocument.Parse(await resumed.Content.ReadAsStringAsync()))
        {
            var question = resumedJson.RootElement.GetProperty("session").GetProperty("currentQuestion");
            Assert.Equal(savedQuestion.Id, question.GetProperty("id").GetString());
            Assert.Equal(savedQuestion.Title, question.GetProperty("title").GetString());
            Assert.False(question.TryGetProperty("correctOptionId", out _));
            Assert.False(question.TryGetProperty("referenceSolution", out _));
        }

        var answer = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/answer", new { optionId = "get-default" });
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        using (var answerJson = JsonDocument.Parse(await answer.Content.ReadAsStringAsync()))
        {
            Assert.False(answerJson.RootElement.GetProperty("correct").GetBoolean());
            var question = answerJson.RootElement.GetProperty("session").GetProperty("currentQuestion");
            Assert.Equal(savedQuestion.ReferenceSolution, question.GetProperty("feedback").GetProperty("referenceSolution").GetString());
        }

        var retry = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/retry", new { });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        using (var retryJson = JsonDocument.Parse(await retry.Content.ReadAsStringAsync()))
        {
            Assert.True(retryJson.RootElement.GetProperty("available").GetBoolean());
            var nextQuestion = retryJson.RootElement.GetProperty("session").GetProperty("currentQuestion");
            Assert.NotEqual(savedQuestion.Id, nextQuestion.GetProperty("id").GetString());
        }

        var progress = await client.GetFromJsonAsync<JsonElement>("/api/progress");
        var recent = progress.GetProperty("recentAttempts")[0];
        Assert.Equal(savedQuestion.Title, recent.GetProperty("questionTitle").GetString());
        Assert.Equal("GetValueOrDefault", recent.GetProperty("yourAnswer").GetString());
        Assert.Equal(savedQuestion.ReferenceSolution, recent.GetProperty("referenceSolution").GetString());
    }

    [Fact]
    public async Task AccountsCanResumeTheirOwnRoundButCannotReadAnotherAccountsProgress()
    {
        var adaEmail = $"ada-{Guid.NewGuid():N}@example.test";
        var graceEmail = $"grace-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        var ada = factory.CreateClient();
        var grace = factory.CreateClient();

        try
        {
            var registration = await ada.PostAsJsonAsync("/api/auth/register", new { email = adaEmail, password });
            Assert.Equal(HttpStatusCode.OK, registration.StatusCode);

            var startResponse = await ada.PostAsJsonAsync("/api/sessions", new
            {
                topicIds = new[] { "foundations" },
                difficulty = "medium"
            });
            Assert.Equal(HttpStatusCode.Created, startResponse.StatusCode);
            using var startedJson = JsonDocument.Parse(await startResponse.Content.ReadAsStringAsync());
            var startedSession = startedJson.RootElement.GetProperty("session");
            var sessionId = startedSession.GetProperty("id").GetString()!;
            var currentQuestion = startedSession.GetProperty("currentQuestion");
            Assert.Equal("fill-blank", currentQuestion.GetProperty("type").GetString());
            Assert.False(currentQuestion.TryGetProperty("correctOptionId", out _));
            Assert.False(currentQuestion.TryGetProperty("explanation", out _));
            Assert.False(currentQuestion.TryGetProperty("referenceSolution", out _));
            var questionId = currentQuestion.GetProperty("id").GetString()!;
            var optionIdsAtStart = currentQuestion.GetProperty("options").EnumerateArray()
                .Select(option => option.GetProperty("id").GetString()).ToArray();

            var wrongQuestionDraft = await ada.PostAsJsonAsync($"/api/sessions/{sessionId}/draft", new { code = "var draft = true;" });
            Assert.Equal(HttpStatusCode.BadRequest, wrongQuestionDraft.StatusCode);

            var hintResponse = await ada.PostAsJsonAsync($"/api/sessions/{sessionId}/hint", new { });
            Assert.Equal(HttpStatusCode.OK, hintResponse.StatusCode);
            using var hintJson = JsonDocument.Parse(await hintResponse.Content.ReadAsStringAsync());
            var revealedHint = hintJson.RootElement.GetProperty("hint").GetString();
            Assert.False(string.IsNullOrWhiteSpace(revealedHint));
            var resumedAfterHint = await ada.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            var restoredQuestion = resumedAfterHint.GetProperty("session").GetProperty("currentQuestion");
            Assert.Equal(questionId, restoredQuestion.GetProperty("id").GetString());
            var restoredOptionIds = restoredQuestion.GetProperty("options").EnumerateArray()
                .Select(option => option.GetProperty("id").GetString()).ToArray();
            Assert.Equal(optionIdsAtStart, restoredOptionIds);
            Assert.Equal(1, restoredQuestion.GetProperty("hintsUsed").GetInt32());
            Assert.Equal(revealedHint, restoredQuestion.GetProperty("hintsRevealed")[0].GetString());
            Assert.False(restoredQuestion.TryGetProperty("explanation", out _));
            Assert.False(restoredQuestion.TryGetProperty("referenceSolution", out _));

            var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));
            var originalQuestion = bank.Questions.Single(question => question.Id == questionId);
            var wrongOptionId = originalQuestion.Options.First(option => option.Id != originalQuestion.CorrectOptionId).Id;
            var missedResponse = await ada.PostAsJsonAsync($"/api/sessions/{sessionId}/answer", new { optionId = wrongOptionId });
            Assert.Equal(HttpStatusCode.OK, missedResponse.StatusCode);
            using var missedJson = JsonDocument.Parse(await missedResponse.Content.ReadAsStringAsync());
            Assert.False(missedJson.RootElement.GetProperty("correct").GetBoolean());
            Assert.True(missedJson.RootElement.GetProperty("canRetry").GetBoolean());
            Assert.Equal(originalQuestion.Explanation, missedJson.RootElement.GetProperty("explanation").GetString());
            Assert.Equal(originalQuestion.ReferenceSolution, missedJson.RootElement.GetProperty("referenceSolution").GetString());
            var resumedAfterMiss = await ada.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            var restoredFeedback = resumedAfterMiss.GetProperty("session").GetProperty("currentQuestion").GetProperty("feedback");
            Assert.False(restoredFeedback.GetProperty("correct").GetBoolean());
            Assert.Equal(originalQuestion.Explanation, restoredFeedback.GetProperty("explanation").GetString());
            Assert.Equal(originalQuestion.ReferenceSolution, restoredFeedback.GetProperty("referenceSolution").GetString());

            var lateHintResponse = await ada.PostAsJsonAsync($"/api/sessions/{sessionId}/hint", new { });
            Assert.Equal(HttpStatusCode.Conflict, lateHintResponse.StatusCode);
            using var lateHintJson = JsonDocument.Parse(await lateHintResponse.Content.ReadAsStringAsync());
            Assert.Equal("Hints are only available before answering.", lateHintJson.RootElement.GetProperty("message").GetString());
            var resumedAfterLateHint = await ada.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            var questionAfterLateHint = resumedAfterLateHint.GetProperty("session").GetProperty("currentQuestion");
            Assert.Equal(1, questionAfterLateHint.GetProperty("hintsUsed").GetInt32());
            Assert.Equal(1, questionAfterLateHint.GetProperty("hintsRevealed").GetArrayLength());
            var missedProgress = await ada.GetFromJsonAsync<JsonElement>("/api/progress");
            Assert.Equal(1, missedProgress.GetProperty("cardsAttempted").GetInt32());
            var missedHistory = missedProgress.GetProperty("recentAttempts");
            Assert.Equal(1, missedHistory.GetArrayLength());
            var missedAttempt = missedHistory[0];
            Assert.Equal(originalQuestion.Title, missedAttempt.GetProperty("questionTitle").GetString());
            Assert.Equal("incorrect", missedAttempt.GetProperty("outcome").GetString());
            Assert.False(missedAttempt.GetProperty("correct").GetBoolean());
            Assert.Equal(1, missedAttempt.GetProperty("hintsUsed").GetInt32());
            Assert.Equal(originalQuestion.Options.Single(option => option.Id == wrongOptionId).Text,
                missedAttempt.GetProperty("yourAnswer").GetString());
            Assert.Equal(originalQuestion.Explanation, missedAttempt.GetProperty("explanation").GetString());
            var missedAttemptId = missedAttempt.GetProperty("id").GetGuid();
            var focusedRetryDuringRound = await ada.PostAsJsonAsync(
                $"/api/practice-attempts/{missedAttemptId}/retry", new { });
            Assert.Equal(HttpStatusCode.Conflict, focusedRetryDuringRound.StatusCode);

            var secondChoice = await ada.PostAsJsonAsync($"/api/sessions/{sessionId}/answer", new
            {
                optionId = originalQuestion.CorrectOptionId
            });
            Assert.Equal(HttpStatusCode.Conflict, secondChoice.StatusCode);
            var afterRejectedGuess = await ada.GetFromJsonAsync<JsonElement>("/api/progress");
            Assert.Equal(1, afterRejectedGuess.GetProperty("cardsAttempted").GetInt32());

            var retryResponse = await ada.PostAsJsonAsync($"/api/sessions/{sessionId}/retry", new { });
            Assert.Equal(HttpStatusCode.OK, retryResponse.StatusCode);
            using var retryJson = JsonDocument.Parse(await retryResponse.Content.ReadAsStringAsync());
            Assert.True(retryJson.RootElement.GetProperty("available").GetBoolean());
            var retryQuestionId = retryJson.RootElement.GetProperty("session").GetProperty("currentQuestion").GetProperty("id").GetString()!;
            var retryQuestion = bank.Questions.Single(question => question.Id == retryQuestionId);
            Assert.NotEqual(originalQuestion.Id, retryQuestion.Id);
            Assert.Equal(originalQuestion.VariantFamily, retryQuestion.VariantFamily);
            Assert.Equal(originalQuestion.Difficulty, retryQuestion.Difficulty);
            var answerResponse = await ada.PostAsJsonAsync($"/api/sessions/{sessionId}/answer", new { optionId = retryQuestion.CorrectOptionId });
            Assert.Equal(HttpStatusCode.OK, answerResponse.StatusCode);
            using var answerJson = JsonDocument.Parse(await answerResponse.Content.ReadAsStringAsync());
            Assert.True(answerJson.RootElement.GetProperty("correct").GetBoolean());
            Assert.False(answerJson.RootElement.GetProperty("session").GetProperty("currentQuestion")
                .GetProperty("feedback").GetProperty("canRetry").GetBoolean());

            var resumed = await ada.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            Assert.Equal(sessionId, resumed.GetProperty("session").GetProperty("id").GetString());
            Assert.True(resumed.GetProperty("session").GetProperty("currentQuestion")
                .GetProperty("feedback").GetProperty("correct").GetBoolean());

            var progressResponse = await ada.GetAsync("/api/progress");
            Assert.Equal("no-store", progressResponse.Headers.CacheControl?.ToString());
            using var progressJson = JsonDocument.Parse(await progressResponse.Content.ReadAsStringAsync());
            var adaProgress = progressJson.RootElement;
            Assert.Equal(2, adaProgress.GetProperty("cardsAttempted").GetInt32());
            var adaHistory = adaProgress.GetProperty("recentAttempts");
            Assert.Equal(2, adaHistory.GetArrayLength());
            Assert.Contains(adaHistory.EnumerateArray(), attempt =>
                attempt.GetProperty("questionTitle").GetString() == retryQuestion.Title && attempt.GetProperty("correct").GetBoolean());

            var graceRegistration = await grace.PostAsJsonAsync("/api/auth/register", new { email = graceEmail, password });
            Assert.Equal(HttpStatusCode.OK, graceRegistration.StatusCode);
            var crossAccountSession = await grace.GetAsync($"/api/sessions/{sessionId}");
            Assert.Equal(HttpStatusCode.NotFound, crossAccountSession.StatusCode);
            var graceProgress = await grace.GetFromJsonAsync<JsonElement>("/api/progress");
            Assert.Equal(0, graceProgress.GetProperty("cardsAttempted").GetInt32());
            Assert.Equal(0, graceProgress.GetProperty("recentAttempts").GetArrayLength());

            var interfaceRound = await grace.PostAsJsonAsync("/api/sessions", new
            {
                topicIds = new[] { "interfaces" },
                difficulty = "hard"
            });
            Assert.Equal(HttpStatusCode.Created, interfaceRound.StatusCode);
            using var interfaceJson = JsonDocument.Parse(await interfaceRound.Content.ReadAsStringAsync());
            var interfaceSession = interfaceJson.RootElement.GetProperty("session");
            var interfaceSessionId = interfaceSession.GetProperty("id").GetString()!;
            var interfaceTotal = interfaceSession.GetProperty("total").GetInt32();
            var foundCodeCard = false;
            var objectiveSolvedCount = 0;

            for (var position = 0; position < interfaceTotal; position++)
            {
                var liveSession = await grace.GetFromJsonAsync<JsonElement>($"/api/sessions/{interfaceSessionId}");
                var liveQuestion = liveSession.GetProperty("currentQuestion");
                var liveQuestionId = liveQuestion.GetProperty("id").GetString()!;
                var question = bank.Questions.Single(item => item.Id == liveQuestionId);

                if (question.Type == "write-method")
                {
                    const string codeDraft = "public decimal Apply(decimal price, decimal discount) => Math.Max(0m, price - discount);";
                    var draftResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/draft", new { code = codeDraft });
                    Assert.Equal(HttpStatusCode.NoContent, draftResponse.StatusCode);
                    var resumedDraft = await grace.GetFromJsonAsync<JsonElement>("/api/sessions/current");
                    Assert.Equal(codeDraft, resumedDraft.GetProperty("session").GetProperty("currentQuestion").GetProperty("draft").GetString());
                    var privateDraft = await ada.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/draft", new { code = "not yours" });
                    Assert.Equal(HttpStatusCode.NotFound, privateDraft.StatusCode);
                    var oversizedDraft = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/draft", new { code = new string('x', 20001) });
                    Assert.Equal(HttpStatusCode.BadRequest, oversizedDraft.StatusCode);

                    var codeResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/code", new
                    {
                        code = codeDraft
                    });
                    Assert.Equal(HttpStatusCode.OK, codeResponse.StatusCode);
                    using var codeJson = JsonDocument.Parse(await codeResponse.Content.ReadAsStringAsync());
                    Assert.True(codeJson.RootElement.GetProperty("openResponse").GetBoolean());
                    Assert.False(codeJson.RootElement.GetProperty("codingExecutionEnabled").GetBoolean());

                    var beforeReview = await grace.GetFromJsonAsync<JsonElement>("/api/progress");
                    Assert.Equal(objectiveSolvedCount, beforeReview.GetProperty("cardsAttempted").GetInt32());
                    Assert.Equal(0, beforeReview.GetProperty("reviewedCodeCards").GetInt32());
                    var codeHistoryBeforeReview = beforeReview.GetProperty("recentAttempts").EnumerateArray()
                        .Single(attempt => attempt.GetProperty("questionTitle").GetString() == question.Title);
                    Assert.Equal("open-response", codeHistoryBeforeReview.GetProperty("outcome").GetString());
                    Assert.Equal(JsonValueKind.Null, codeHistoryBeforeReview.GetProperty("correct").ValueKind);
                    Assert.False(codeHistoryBeforeReview.GetProperty("reviewed").GetBoolean());
                    Assert.Equal(codeDraft, codeHistoryBeforeReview.GetProperty("yourAnswer").GetString());

                    var reviewResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/review", new { });
                    Assert.Equal(HttpStatusCode.OK, reviewResponse.StatusCode);
                    var persistedReview = await grace.GetFromJsonAsync<JsonElement>($"/api/sessions/{interfaceSessionId}");
                    Assert.True(persistedReview.GetProperty("currentQuestion").GetProperty("feedback")
                        .GetProperty("reviewed").GetBoolean());
                    Assert.True(persistedReview.GetProperty("currentQuestion").GetProperty("feedback")
                        .GetProperty("canRetry").GetBoolean());
                    var afterReview = await grace.GetFromJsonAsync<JsonElement>("/api/progress");
                    Assert.Equal(1, afterReview.GetProperty("reviewedCodeCards").GetInt32());
                    Assert.Equal(objectiveSolvedCount, afterReview.GetProperty("cardsAttempted").GetInt32());
                    var codeHistoryAfterReview = afterReview.GetProperty("recentAttempts").EnumerateArray()
                        .Single(attempt => attempt.GetProperty("questionTitle").GetString() == question.Title);
                    Assert.True(codeHistoryAfterReview.GetProperty("reviewed").GetBoolean());

                    var codeRetryResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/retry", new { });
                    Assert.Equal(HttpStatusCode.OK, codeRetryResponse.StatusCode);
                    using var codeRetryJson = JsonDocument.Parse(await codeRetryResponse.Content.ReadAsStringAsync());
                    Assert.True(codeRetryJson.RootElement.GetProperty("available").GetBoolean());
                    var codeRetryQuestionId = codeRetryJson.RootElement.GetProperty("session").GetProperty("currentQuestion").GetProperty("id").GetString()!;
                    var codeRetryQuestion = bank.Questions.Single(item => item.Id == codeRetryQuestionId);
                    Assert.NotEqual(question.Id, codeRetryQuestion.Id);
                    Assert.Equal(question.VariantFamily, codeRetryQuestion.VariantFamily);
                    Assert.Equal(question.Difficulty, codeRetryQuestion.Difficulty);
                    Assert.True(codeRetryJson.RootElement.GetProperty("session").GetProperty("currentQuestion").GetProperty("draft").ValueKind == JsonValueKind.Null);

                    if (codeRetryQuestion.Type == "write-method")
                    {
                        var secondCodeResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/code", new
                        {
                            code = codeRetryQuestion.ReferenceSolution
                        });
                        Assert.Equal(HttpStatusCode.OK, secondCodeResponse.StatusCode);
                        var secondReviewResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/review", new { });
                        Assert.Equal(HttpStatusCode.OK, secondReviewResponse.StatusCode);
                    }
                    else
                    {
                        Assert.Equal("fix-bug", codeRetryQuestion.Type);
                        var wrongOption = codeRetryQuestion.Options.First(option => option.Id != codeRetryQuestion.CorrectOptionId);
                        var retryAnswer = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/answer", new
                        {
                            optionId = wrongOption.Id
                        });
                        Assert.Equal(HttpStatusCode.OK, retryAnswer.StatusCode);
                        objectiveSolvedCount++;
                        var progressAfterRetry = await grace.GetFromJsonAsync<JsonElement>("/api/progress");
                        Assert.Equal(objectiveSolvedCount, progressAfterRetry.GetProperty("cardsAttempted").GetInt32());
                    }

                    var exhaustedRetryResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/retry", new { });
                    Assert.Equal(HttpStatusCode.OK, exhaustedRetryResponse.StatusCode);
                    using var exhaustedRetryJson = JsonDocument.Parse(await exhaustedRetryResponse.Content.ReadAsStringAsync());
                    Assert.False(exhaustedRetryJson.RootElement.GetProperty("available").GetBoolean());
                    Assert.Contains("concept", exhaustedRetryJson.RootElement.GetProperty("message").GetString()!);
                    Assert.Equal(codeRetryQuestionId, exhaustedRetryJson.RootElement.GetProperty("session").GetProperty("currentQuestion")
                        .GetProperty("id").GetString());
                    Assert.False(exhaustedRetryJson.RootElement.GetProperty("session").GetProperty("currentQuestion")
                        .GetProperty("feedback").GetProperty("canRetry").GetBoolean());
                    var afterRetry = await grace.GetFromJsonAsync<JsonElement>("/api/progress");
                    Assert.Equal(codeRetryQuestion.Type == "write-method" ? 2 : 1, afterRetry.GetProperty("reviewedCodeCards").GetInt32());
                    foundCodeCard = true;
                    break;
                }

                var objectiveResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/answer", new
                {
                    optionId = question.CorrectOptionId
                });
                Assert.Equal(HttpStatusCode.OK, objectiveResponse.StatusCode);
                objectiveSolvedCount++;
                var advanceResponse = await grace.PostAsJsonAsync($"/api/sessions/{interfaceSessionId}/advance", new { });
                Assert.Equal(HttpStatusCode.OK, advanceResponse.StatusCode);
            }

            Assert.True(foundCodeCard, "The hard interface pool includes a self-reviewed code exercise.");
        }
        finally
        {
            await DeleteUser(adaEmail);
            await DeleteUser(graceEmail);
            ada.Dispose();
            grace.Dispose();
        }
    }

    [Fact]
    public async Task StartingAFocusedRoundAvoidsTheLearnersRecentCardsWhenFreshCardsRemain()
    {
        var email = $"recent-round-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var client = factory.CreateClient();
        var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));
        var recentQuestions = bank.Questions
            .Where(question => question.TopicId == "linq" && question.Difficulty == "easy")
            .Take(5)
            .ToList();
        var recentIds = recentQuestions.Select(question => question.Id).ToHashSet(StringComparer.Ordinal);

        try
        {
            var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
            Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
            await SeedCompletedHistoryAsync(email, recentQuestions);

            var start = await client.PostAsJsonAsync("/api/sessions", new
            {
                topicIds = new[] { "linq" },
                difficulty = "easy"
            });
            Assert.Equal(HttpStatusCode.Created, start.StatusCode);
            using var startJson = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
            Assert.False(startJson.RootElement.GetProperty("sparse").GetBoolean());
            var sessionId = Guid.Parse(startJson.RootElement.GetProperty("session").GetProperty("id").GetString()!);

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var selectedIds = await db.SessionQuestions
                .Where(question => question.SessionId == sessionId)
                .OrderBy(question => question.Position)
                .Select(question => question.QuestionId)
                .ToListAsync();

            Assert.Equal(5, selectedIds.Count);
            Assert.Equal(5, selectedIds.Distinct(StringComparer.Ordinal).Count());
            Assert.Empty(selectedIds.Where(recentIds.Contains));
        }
        finally
        {
            await DeleteUser(email);
        }
    }

    [Fact]
    public async Task InRoundRetrySkipsVariantsAlreadyAttemptedByTheLearner()
    {
        var email = $"retry-seen-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var client = factory.CreateClient();

        try
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(
                "/api/auth/register", new { email, password })).StatusCode);
            var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));
            var family = bank.Questions
                .GroupBy(question => new { question.TopicId, question.Difficulty, question.VariantFamily })
                .First(group => group.Count() == 2 && group.All(question => question.Type != "write-method"));
            var original = family.First();
            var alreadySeen = family.Last();
            await SeedCompletedHistoryAsync(email, [alreadySeen]);

            Guid sessionId;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
                var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The test account was not created.");
                var session = new PracticeSession
                {
                    UserId = user.Id,
                    BankVersion = bank.BankVersion,
                    Difficulty = original.Difficulty,
                    TopicIdsJson = JsonSerializer.Serialize(new[] { original.TopicId })
                };
                session.Questions.Add(new SessionQuestion
                {
                    Session = session,
                    QuestionId = original.Id,
                    QuestionSnapshotJson = PracticeQuestionSnapshots.Capture(original),
                    Position = 0
                });
                db.PracticeSessions.Add(session);
                await db.SaveChangesAsync();
                sessionId = session.Id;
            }

            var wrongOption = original.Options.First(option => option.Id != original.CorrectOptionId);
            var answerResponse = await client.PostAsJsonAsync(
                $"/api/sessions/{sessionId}/answer", new { optionId = wrongOption.Id });
            Assert.Equal(HttpStatusCode.OK, answerResponse.StatusCode);
            using (var answerJson = JsonDocument.Parse(await answerResponse.Content.ReadAsStringAsync()))
            {
                Assert.False(answerJson.RootElement.GetProperty("canRetry").GetBoolean());
                Assert.False(answerJson.RootElement.GetProperty("session").GetProperty("currentQuestion")
                    .GetProperty("feedback").GetProperty("canRetry").GetBoolean());
            }

            var retryResponse = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/retry", new { });
            Assert.Equal(HttpStatusCode.OK, retryResponse.StatusCode);
            using var retryJson = JsonDocument.Parse(await retryResponse.Content.ReadAsStringAsync());
            Assert.False(retryJson.RootElement.GetProperty("available").GetBoolean());
            Assert.Contains("every available variation", retryJson.RootElement.GetProperty("message").GetString()!.ToLowerInvariant());
            var currentQuestion = retryJson.RootElement.GetProperty("session").GetProperty("currentQuestion");
            Assert.Equal(original.Id, currentQuestion.GetProperty("id").GetString());
            Assert.False(currentQuestion.GetProperty("feedback").GetProperty("canRetry").GetBoolean());
        }
        finally
        {
            await DeleteUser(email);
        }
    }

    [Fact]
    public async Task HistoryRetryStartsAnUnseenVariationOnlyForTheAttemptOwner()
    {
        var adaEmail = $"history-ada-{Guid.NewGuid():N}@example.test";
        var graceEmail = $"history-grace-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var ada = factory.CreateClient();
        using var grace = factory.CreateClient();

        try
        {
            Assert.Equal(HttpStatusCode.OK, (await ada.PostAsJsonAsync("/api/auth/register", new { email = adaEmail, password })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await grace.PostAsJsonAsync("/api/auth/register", new { email = graceEmail, password })).StatusCode);

            var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));
            var original = bank.Questions.First(question => question.Type != "write-method" &&
                bank.Questions.Any(candidate => candidate.Id != question.Id && candidate.TopicId == question.TopicId &&
                    candidate.Difficulty == question.Difficulty && candidate.VariantFamily == question.VariantFamily));
            var attemptId = await SeedCompletedHistoryAsync(adaEmail, [original]);

            var retryResponse = await ada.PostAsJsonAsync($"/api/practice-attempts/{attemptId}/retry", new { });
            Assert.Equal(HttpStatusCode.Created, retryResponse.StatusCode);
            using var retryJson = JsonDocument.Parse(await retryResponse.Content.ReadAsStringAsync());
            Assert.True(retryJson.RootElement.GetProperty("available").GetBoolean());
            var session = retryJson.RootElement.GetProperty("session");
            Assert.Equal(1, session.GetProperty("total").GetInt32());
            var retriedQuestion = session.GetProperty("currentQuestion");
            var retriedId = retriedQuestion.GetProperty("id").GetString();
            Assert.NotEqual(original.Id, retriedId);
            Assert.False(retriedQuestion.TryGetProperty("correctOptionId", out _));
            Assert.False(retriedQuestion.TryGetProperty("explanation", out _));
            Assert.False(retriedQuestion.TryGetProperty("referenceSolution", out _));
            var bankVariant = bank.Questions.Single(question => question.Id == retriedId);
            Assert.Equal(original.VariantFamily, bankVariant.VariantFamily);
            Assert.Equal(original.TopicId, bankVariant.TopicId);
            Assert.Equal(original.Difficulty, bankVariant.Difficulty);

            var crossAccountRetry = await grace.PostAsJsonAsync($"/api/practice-attempts/{attemptId}/retry", new { });
            Assert.Equal(HttpStatusCode.NotFound, crossAccountRetry.StatusCode);
            var secondRetryWhileFocusedRoundIsOpen = await ada.PostAsJsonAsync($"/api/practice-attempts/{attemptId}/retry", new { });
            Assert.Equal(HttpStatusCode.Conflict, secondRetryWhileFocusedRoundIsOpen.StatusCode);
        }
        finally
        {
            await DeleteUser(adaEmail);
            await DeleteUser(graceEmail);
        }
    }

    [Fact]
    public async Task HistoryRetryExplainsWhenEveryVariantHasAlreadyBeenTried()
    {
        var email = $"history-exhausted-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var client = factory.CreateClient();

        try
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/register", new { email, password })).StatusCode);
            var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));
            var original = bank.Questions.First(question => bank.Questions.Any(candidate => candidate.Id != question.Id &&
                candidate.TopicId == question.TopicId && candidate.Difficulty == question.Difficulty &&
                candidate.VariantFamily == question.VariantFamily));
            var family = bank.Questions.Where(question => question.TopicId == original.TopicId &&
                question.Difficulty == original.Difficulty && question.VariantFamily == original.VariantFamily).ToArray();
            var attemptId = await SeedCompletedHistoryAsync(email, family);

            var response = await client.PostAsJsonAsync($"/api/practice-attempts/{attemptId}/retry", new { });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var retryJson = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.False(retryJson.RootElement.GetProperty("available").GetBoolean());
            Assert.Contains("every variation", retryJson.RootElement.GetProperty("message").GetString()!.ToLowerInvariant());
            var current = await client.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            Assert.Equal(JsonValueKind.Null, current.GetProperty("session").ValueKind);
        }
        finally
        {
            await DeleteUser(email);
        }
    }

    [Fact]
    public async Task LearnerCanSignOutAndLogBackInToResumeTheirRound()
    {
        var email = $"login-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        var client = factory.CreateClient();

        try
        {
            var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
            Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
            var start = await client.PostAsJsonAsync("/api/sessions", new
            {
                topicIds = new[] { "linq" },
                difficulty = "easy"
            });
            Assert.Equal(HttpStatusCode.Created, start.StatusCode);
            using var startJson = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
            var sessionId = startJson.RootElement.GetProperty("session").GetProperty("id").GetString();

            var logout = await client.PostAsJsonAsync("/api/auth/logout", new { });
            Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
            var anonymousIdentity = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
            Assert.False(anonymousIdentity.GetProperty("authenticated").GetBoolean());
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/progress")).StatusCode);

            var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email,
                password = "IncorrectPracticePass2026"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);

            var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var signedInIdentity = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
            Assert.True(signedInIdentity.GetProperty("authenticated").GetBoolean());
            Assert.Equal(email, signedInIdentity.GetProperty("email").GetString());

            var resumed = await client.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            Assert.Equal(sessionId, resumed.GetProperty("session").GetProperty("id").GetString());
        }
        finally
        {
            await DeleteUser(email);
            client.Dispose();
        }
    }

    [Fact]
    public async Task ConcurrentAnswersAndCodeResponsesCreateOnlyOneAttemptPerCard()
    {
        var email = $"concurrent-attempt-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var client = factory.CreateClient();
        var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));

        async Task<Guid> SeedActiveQuestionAsync(PracticeQuestion question)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var account = await users.FindByEmailAsync(email)
                ?? throw new InvalidOperationException("The test account was not created.");
            var session = new PracticeSession
            {
                UserId = account.Id,
                BankVersion = bank.BankVersion,
                Difficulty = question.Difficulty,
                TopicIdsJson = JsonSerializer.Serialize(new[] { question.TopicId })
            };
            session.Questions.Add(new SessionQuestion { Session = session, QuestionId = question.Id, Position = 0 });
            db.PracticeSessions.Add(session);
            await db.SaveChangesAsync();
            return session.Id;
        }

        try
        {
            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsJsonAsync("/api/auth/register", new { email, password })).StatusCode);

            var objective = bank.Questions.First(question => question.Type != "write-method" && question.Options.Count > 0);
            var objectiveSessionId = await SeedActiveQuestionAsync(objective);
            var correctOptionId = objective.CorrectOptionId;
            var answerResponses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
                client.PostAsJsonAsync($"/api/sessions/{objectiveSessionId}/answer", new { optionId = correctOptionId })));
            Assert.Single(answerResponses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Equal(7, answerResponses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
            Assert.All(answerResponses, response => response.Dispose());

            var afterAnswer = await client.GetFromJsonAsync<JsonElement>("/api/progress");
            Assert.Equal(1, afterAnswer.GetProperty("cardsAttempted").GetInt32());
            Assert.Single(afterAnswer.GetProperty("recentAttempts").EnumerateArray());
            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsJsonAsync($"/api/sessions/{objectiveSessionId}/advance", new { })).StatusCode);

            var codeQuestion = bank.Questions.First(question => question.Type == "write-method");
            var codeSessionId = await SeedActiveQuestionAsync(codeQuestion);
            const string code = "public static int Double(int value) => value * 2;";
            var codeResponses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
                client.PostAsJsonAsync($"/api/sessions/{codeSessionId}/code", new { code })));
            Assert.Single(codeResponses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Equal(7, codeResponses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
            Assert.All(codeResponses, response => response.Dispose());

            var afterCode = await client.GetFromJsonAsync<JsonElement>("/api/progress");
            var recentAttempts = afterCode.GetProperty("recentAttempts").EnumerateArray().ToArray();
            Assert.Equal(2, recentAttempts.Length);
            Assert.Single(recentAttempts.Where(attempt => attempt.GetProperty("questionTitle").GetString() == codeQuestion.Title));
            Assert.Equal(0, afterCode.GetProperty("reviewedCodeCards").GetInt32());

            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsJsonAsync($"/api/sessions/{codeSessionId}/review", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsJsonAsync($"/api/sessions/{codeSessionId}/advance", new { })).StatusCode);
            var completedProgress = await client.GetFromJsonAsync<JsonElement>("/api/progress");
            Assert.Equal(1, completedProgress.GetProperty("reviewedCodeCards").GetInt32());
        }
        finally
        {
            await DeleteUser(email);
        }
    }

    [Fact]
    public async Task ConcurrentStartsForOneAccountShareOneInFlightSession()
    {
        var email = $"concurrent-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        var client = factory.CreateClient();
        HttpResponseMessage[]? responses = null;

        try
        {
            var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
            Assert.Equal(HttpStatusCode.OK, registration.StatusCode);

            var starts = Enumerable.Range(0, 8)
                .Select(_ => client.PostAsJsonAsync("/api/sessions", new
                {
                    topicIds = new[] { "linq", "methods", "interfaces", "foundations" },
                    difficulty = "mixed"
                }))
                .ToArray();
            responses = await Task.WhenAll(starts);

            Assert.All(responses, response => Assert.Contains(response.StatusCode,
                new[] { HttpStatusCode.Created, HttpStatusCode.OK }));
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);

            var sessionIds = new List<string>();
            foreach (var response in responses)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var session = json.RootElement.GetProperty("session");
                sessionIds.Add(session.GetProperty("id").GetString()!);
                Assert.Equal(response.StatusCode == HttpStatusCode.OK, json.RootElement.GetProperty("resumed").GetBoolean());
            }
            Assert.Single(sessionIds.Distinct(StringComparer.Ordinal));

            var current = await client.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            Assert.Equal(sessionIds[0], current.GetProperty("session").GetProperty("id").GetString());

            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var account = await users.FindByEmailAsync(email);
            Assert.NotNull(account);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var activeCount = await db.PracticeSessions.CountAsync(session =>
                session.UserId == account!.Id && session.CompletedAt == null);
            Assert.Equal(1, activeCount);
        }
        finally
        {
            if (responses is not null)
                foreach (var response in responses) response.Dispose();
            await DeleteUser(email);
            client.Dispose();
        }
    }

    [Fact]
    public async Task LearnerCanPlayAndCompleteAFiveCardMixedRound()
    {
        var email = $"round-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        var client = factory.CreateClient();
        var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));

        try
        {
            var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
            Assert.Equal(HttpStatusCode.OK, registration.StatusCode);

            var start = await client.PostAsJsonAsync("/api/sessions", new
            {
                topicIds = new[] { "linq", "methods", "interfaces", "foundations" },
                difficulty = "mixed"
            });
            Assert.Equal(HttpStatusCode.Created, start.StatusCode);
            using var startJson = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
            var startedSession = startJson.RootElement.GetProperty("session");
            var sessionId = startedSession.GetProperty("id").GetString()!;
            var total = startedSession.GetProperty("total").GetInt32();
            Assert.Equal(5, total);

            await using (var snapshotScope = factory.Services.CreateAsyncScope())
            {
                var snapshotDb = snapshotScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var snapshots = await snapshotDb.SessionQuestions
                    .Where(question => question.SessionId == Guid.Parse(sessionId))
                    .Select(question => question.QuestionSnapshotJson)
                    .ToArrayAsync();
                Assert.Equal(total, snapshots.Length);
                Assert.All(snapshots, snapshot => Assert.False(string.IsNullOrWhiteSpace(snapshot)));
            }

            var types = new List<string>();
            var topics = new List<string>();
            var questionIds = new List<string>();
            for (var position = 0; position < total; position++)
            {
                var liveSession = await client.GetFromJsonAsync<JsonElement>($"/api/sessions/{sessionId}");
                var currentQuestion = liveSession.GetProperty("currentQuestion");
                var questionId = currentQuestion.GetProperty("id").GetString()!;
                questionIds.Add(questionId);
                var question = bank.Questions.Single(item => item.Id == questionId);
                types.Add(question.Type);
                topics.Add(question.TopicId);

                if (question.Type == "write-method")
                {
                    var code = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/code", new { code = question.ReferenceSolution });
                    Assert.Equal(HttpStatusCode.OK, code.StatusCode);
                    using var codeJson = JsonDocument.Parse(await code.Content.ReadAsStringAsync());
                    Assert.True(codeJson.RootElement.GetProperty("openResponse").GetBoolean());
                    Assert.False(codeJson.RootElement.GetProperty("codingExecutionEnabled").GetBoolean());

                    var review = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/review", new { });
                    Assert.Equal(HttpStatusCode.OK, review.StatusCode);
                    using var reviewJson = JsonDocument.Parse(await review.Content.ReadAsStringAsync());
                    Assert.True(reviewJson.RootElement.GetProperty("reviewed").GetBoolean());
                }
                else
                {
                    var answer = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/answer", new { optionId = question.CorrectOptionId });
                    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
                    using var answerJson = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
                    Assert.True(answerJson.RootElement.GetProperty("correct").GetBoolean());
                }

                var advance = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/advance", new { });
                Assert.Equal(HttpStatusCode.OK, advance.StatusCode);
                using var advanceJson = JsonDocument.Parse(await advance.Content.ReadAsStringAsync());
                Assert.Equal(position == total - 1, advanceJson.RootElement.GetProperty("completed").GetBoolean());
            }

            Assert.Equal(4, types.Take(4).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(4, topics.Take(4).Distinct(StringComparer.Ordinal).Count());
            var completed = await client.GetFromJsonAsync<JsonElement>($"/api/sessions/{sessionId}");
            Assert.True(completed.GetProperty("completed").GetBoolean());
            Assert.Equal(total, completed.GetProperty("position").GetInt32());
            Assert.Equal(JsonValueKind.Null, completed.GetProperty("currentQuestion").ValueKind);

            var resumed = await client.GetFromJsonAsync<JsonElement>("/api/sessions/current");
            Assert.Equal(JsonValueKind.Null, resumed.GetProperty("session").ValueKind);
            var progress = await client.GetFromJsonAsync<JsonElement>("/api/progress");
            var objectiveCount = types.Count(type => type != "write-method");
            var codeCount = types.Count(type => type == "write-method");
            Assert.Equal(objectiveCount, progress.GetProperty("cardsAttempted").GetInt32());
            Assert.Equal(codeCount, progress.GetProperty("reviewedCodeCards").GetInt32());
            Assert.Equal(1, progress.GetProperty("completedSessions").GetInt32());

            var nextStart = await client.PostAsJsonAsync("/api/sessions", new
            {
                topicIds = new[] { "linq", "methods", "interfaces", "foundations" },
                difficulty = "mixed"
            });
            Assert.Equal(HttpStatusCode.Created, nextStart.StatusCode);
            using var nextStartJson = JsonDocument.Parse(await nextStart.Content.ReadAsStringAsync());
            var nextSession = nextStartJson.RootElement.GetProperty("session");
            var nextSessionId = Guid.Parse(nextSession.GetProperty("id").GetString()!);
            Assert.NotEqual(Guid.Parse(sessionId), nextSessionId);

            await using var verifyScope = factory.Services.CreateAsyncScope();
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var nextQuestionIds = await db.PracticeSessions
                .Where(session => session.Id == nextSessionId)
                .SelectMany(session => session.Questions)
                .Select(question => question.QuestionId)
                .ToListAsync();
            Assert.Equal(5, nextQuestionIds.Count);
            Assert.Empty(questionIds.Intersect(nextQuestionIds, StringComparer.Ordinal));
        }
        finally
        {
            await DeleteUser(email);
            client.Dispose();
        }
    }

    [Fact]
    public async Task SparseRoundExplainsItsSizeAndEveryAvailableCardCanBeCompleted()
    {
        var email = $"sparse-{Guid.NewGuid():N}@example.test";
        const string password = "PracticePass2026";
        using var sparseFactory = new SparsePracticeApiFactory();
        var client = sparseFactory.CreateClient();
        var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));
        bank.Questions = bank.Questions.Where(question => question.TopicId == "foundations" && question.Difficulty == "hard")
            .Take(4).ToList();
        var availableQuestions = bank.Questions;
        Assert.InRange(availableQuestions.Count, 1, 4);

        try
        {
            var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
            Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
            var start = await client.PostAsJsonAsync("/api/sessions", new
            {
                topicIds = new[] { "foundations" },
                difficulty = "hard"
            });
            Assert.Equal(HttpStatusCode.Created, start.StatusCode);
            using var startJson = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
            Assert.True(startJson.RootElement.GetProperty("sparse").GetBoolean());
            var session = startJson.RootElement.GetProperty("session");
            var sessionId = session.GetProperty("id").GetString()!;
            Assert.Equal(availableQuestions.Count, session.GetProperty("total").GetInt32());

            for (var position = 0; position < availableQuestions.Count; position++)
            {
                var liveSession = await client.GetFromJsonAsync<JsonElement>($"/api/sessions/{sessionId}");
                var current = liveSession.GetProperty("currentQuestion");
                var question = bank.Questions.Single(item => item.Id == current.GetProperty("id").GetString());
                Assert.Equal("foundations", question.TopicId);
                Assert.Equal("hard", question.Difficulty);

                if (question.Type == "write-method")
                {
                    var code = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/code", new { code = question.ReferenceSolution });
                    Assert.Equal(HttpStatusCode.OK, code.StatusCode);
                    var review = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/review", new { });
                    Assert.Equal(HttpStatusCode.OK, review.StatusCode);
                }
                else
                {
                    var answer = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/answer", new { optionId = question.CorrectOptionId });
                    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
                }

                var advance = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/advance", new { });
                Assert.Equal(HttpStatusCode.OK, advance.StatusCode);
            }

            var completed = await client.GetFromJsonAsync<JsonElement>($"/api/sessions/{sessionId}");
            Assert.True(completed.GetProperty("completed").GetBoolean());
            var progress = await client.GetFromJsonAsync<JsonElement>("/api/progress");
            Assert.Equal(1, progress.GetProperty("completedSessions").GetInt32());
        }
        finally
        {
            await DeleteUser(email, sparseFactory.Services);
            client.Dispose();
        }
    }

    private async Task DeleteUser(string email, IServiceProvider? services = null)
    {
        await using var scope = (services ?? factory.Services).CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByEmailAsync(email);
        if (user is not null)
            await users.DeleteAsync(user);
    }
}

public sealed class PracticeApiFactory : WebApplicationFactory<global::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");
}

public sealed class SparsePracticeApiFactory : WebApplicationFactory<global::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<QuestionBankDocument>();
            var bank = QuestionBankLoader.Load(Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));
            bank.Questions = bank.Questions.Where(question => question.TopicId == "foundations" && question.Difficulty == "hard")
                .Take(4).ToList();
            services.AddSingleton(bank);
        });
    }
}
