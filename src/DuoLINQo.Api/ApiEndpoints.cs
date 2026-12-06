using System.Security.Claims;
using System.Text.Json;
using DuoLINQo.Api.Data;
using DuoLINQo.Api.Models;
using DuoLINQo.Api.QuestionBank;
using DuoLINQo.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DuoLINQo.Api;

public static class ApiEndpoints
{
    public static void Map(WebApplication app)
    {
        MapAccounts(app);
        MapPractice(app);
        MapHealth(app);
    }

    private static void MapAccounts(WebApplication app)
    {
        var accounts = app.MapGroup("/api/auth").WithTags("Accounts");
        accounts.MapGet("/me", (ClaimsPrincipal user) =>
        {
            if (user.Identity?.IsAuthenticated != true)
                return Results.Ok(new { authenticated = false });
            return Results.Ok(new { authenticated = true, email = user.FindFirstValue(ClaimTypes.Email) });
        });

        accounts.MapPost("/register", async (RegisterRequest request,
            UserManager<AppUser> users, SignInManager<AppUser> signIn, HttpContext context) =>
        {
            var email = request.Email?.Trim();
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') ||
                string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 10)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["account"] = ["Use a valid email and a password with at least 10 characters."]
                });

            var user = new AppUser { UserName = email, Email = email };
            var result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded)
            {
                var errors = result.Errors.GroupBy(error => error.Code)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());
                return Results.ValidationProblem(errors);
            }

            await signIn.SignInAsync(user, isPersistent: true);
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new { authenticated = true, email = user.Email });
        });

        accounts.MapPost("/login", async (LoginRequest request,
            UserManager<AppUser> users, SignInManager<AppUser> signIn, HttpContext context) =>
        {
            var email = request.Email?.Trim();
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Password))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["account"] = ["Enter your email and password."]
                });

            var user = await users.FindByEmailAsync(email);
            if (user is null)
                return Results.Problem("Email or password did not match.", statusCode: StatusCodes.Status401Unauthorized);

            var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
            if (!result.Succeeded)
                return Results.Problem("Email or password did not match.", statusCode: StatusCodes.Status401Unauthorized);

            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new { authenticated = true, email = user.Email });
        });

        accounts.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.Ok(new { authenticated = false });
        });
    }

    private static void MapPractice(WebApplication app)
    {
        var practice = app.MapGroup("/api").RequireAuthorization();

        practice.MapGet("/questions/topics", (QuestionBankDocument bank) => Results.Ok(bank.Topics));

        practice.MapGet("/progress", async (ClaimsPrincipal user, AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var summary = await ProgressReader.ReadAsync(db, userId, cancellationToken);
            var recentAttempts = await ProgressReader.ReadRecentAsync(db, userId, bank, cancellationToken);
            return Results.Ok(new
            {
                summary.CardsAttempted,
                summary.ReviewedCodeCards,
                summary.CompletedSessions,
                recentAttempts
            });
        });

        practice.MapGet("/sessions/current", async (ClaimsPrincipal user, AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var session = await LoadCurrentSession(db, userId);
            var seenQuestionIds = session is null ? null : await LoadSeenQuestionIdsForCurrentAsync(db, userId, session, bank, cancellationToken);
            return Results.Ok(new { session = session is null ? null : ToSessionView(session, bank, seenQuestionIds) });
        });

        practice.MapPost("/sessions", async (StartSessionRequest request, ClaimsPrincipal user,
            AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var existing = await LoadCurrentSession(db, userId);
            if (existing is not null)
            {
                var seenQuestionIds = await LoadSeenQuestionIdsForCurrentAsync(db, userId, existing, bank, cancellationToken);
                return Results.Ok(new { resumed = true, session = ToSessionView(existing, bank, seenQuestionIds) });
            }

            var topicIds = (request.TopicIds ?? []).Distinct(StringComparer.Ordinal).ToArray();
            if (topicIds.Length == 0 || topicIds.Any(id => bank.Topics.All(topic => topic.Id != id)))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["topicIds"] = ["Choose one or more available topics."]
                });
            var difficulty = request.Difficulty?.ToLowerInvariant();
            if (difficulty is not ("mixed" or "easy" or "medium" or "hard"))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["difficulty"] = ["Choose mixed, easy, medium, or hard."]
                });

            var pool = bank.Questions.Where(question => topicIds.Contains(question.TopicId, StringComparer.Ordinal) &&
                (difficulty == "mixed" || question.Difficulty == difficulty)).ToList();
            if (pool.Count == 0)
                return Results.Problem("No questions match that selection yet. Try another topic or level.", statusCode: StatusCodes.Status422UnprocessableEntity);

            var recentIds = await db.PracticeAttempts.Where(attempt => attempt.UserId == userId)
                .OrderByDescending(attempt => attempt.CreatedAt).Select(attempt => attempt.QuestionId)
                .Distinct().Take(30).ToListAsync(cancellationToken);
            var selected = SessionPlanner.Select(pool, recentIds, 5);
            var session = new PracticeSession
            {
                UserId = userId,
                BankVersion = bank.BankVersion,
                Difficulty = difficulty!,
                TopicIdsJson = JsonSerializer.Serialize(topicIds),
                Questions = selected.Select((question, position) => new SessionQuestion
                {
                    QuestionId = question.Id,
                    Position = position,
                    QuestionSnapshotJson = PracticeQuestionSnapshots.Capture(question)
                }).ToList()
            };
            db.PracticeSessions.Add(session);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (IsActiveSessionConflict(exception))
            {
                db.ChangeTracker.Clear();
                var resumed = await LoadCurrentSession(db, userId);
                if (resumed is null) throw;
                var seenQuestionIds = await LoadSeenQuestionIdsForCurrentAsync(db, userId, resumed, bank, cancellationToken);
                return Results.Ok(new { resumed = true, session = ToSessionView(resumed, bank, seenQuestionIds) });
            }
            return Results.Created($"/api/sessions/{session.Id}", new
            {
                resumed = false,
                sparse = selected.Count < 5,
                session = ToSessionView(session, bank)
            });
        });

        practice.MapPost("/practice-attempts/{attemptId:guid}/retry", async (Guid attemptId,
            ClaimsPrincipal user, AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var previousAttempt = await db.PracticeAttempts
                .Include(attempt => attempt.Session)
                .ThenInclude(session => session.Questions)
                .SingleOrDefaultAsync(attempt => attempt.Id == attemptId && attempt.UserId == userId, cancellationToken);
            if (previousAttempt is null) return Results.NotFound();

            var previousQuestion = previousAttempt.Session.Questions
                .SingleOrDefault(question => question.QuestionId == previousAttempt.QuestionId);
            var original = PracticeQuestionSnapshots.TryResolve(previousAttempt.QuestionSnapshotJson, previousAttempt.QuestionId)
                ?? PracticeQuestionSnapshots.TryResolve(previousQuestion, previousAttempt.QuestionId, bank);
            if (original is null)
                return Results.Ok(new { available = false, message = "That question is no longer available in the current bank." });

            var active = await LoadCurrentSession(db, userId);
            if (active is not null)
                return Results.Conflict(new { message = "Finish your current round before starting a focused variation." });

            var alternatives = bank.Questions.Where(question => question.Id != original.Id &&
                question.TopicId == original.TopicId && question.Difficulty == original.Difficulty &&
                question.VariantFamily == original.VariantFamily).ToList();
            if (alternatives.Count == 0)
                return Results.Ok(new { available = false, message = "No fresh variation for this concept is in the bank yet." });
            var alternativeIds = alternatives.Select(question => question.Id).ToArray();
            var seenIds = await db.PracticeAttempts.Where(attempt => attempt.UserId == userId &&
                    alternativeIds.Contains(attempt.QuestionId))
                .Select(attempt => attempt.QuestionId).Distinct().ToListAsync(cancellationToken);
            var seen = seenIds.ToHashSet(StringComparer.Ordinal);
            var unseen = alternatives.Where(question => !seen.Contains(question.Id)).ToList();
            if (unseen.Count == 0)
                return Results.Ok(new { available = false, message = "You have tried every variation of this concept at this level." });

            var candidate = SessionPlanner.Select(unseen, Array.Empty<string>(), 1).Single();
            var session = new PracticeSession
            {
                UserId = userId,
                BankVersion = bank.BankVersion,
                Difficulty = original.Difficulty,
                TopicIdsJson = JsonSerializer.Serialize(new[] { original.TopicId }),
                Questions = [new SessionQuestion
                {
                    QuestionId = candidate.Id,
                    Position = 0,
                    QuestionSnapshotJson = PracticeQuestionSnapshots.Capture(candidate)
                }]
            };
            db.PracticeSessions.Add(session);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (IsActiveSessionConflict(exception))
            {
                db.ChangeTracker.Clear();
                return Results.Conflict(new { message = "Finish your current round before starting a focused variation." });
            }

            return Results.Created($"/api/sessions/{session.Id}", new
            {
                available = true,
                session = ToSessionView(session, bank)
            });
        });

        practice.MapGet("/sessions/{id:guid}", async (Guid id, ClaimsPrincipal user, AppDbContext db,
            QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var session = await LoadSession(db, id, userId);
            var seenQuestionIds = session is null ? null : await LoadSeenQuestionIdsForCurrentAsync(db, userId, session, bank, cancellationToken);
            return session is null ? Results.NotFound() : Results.Ok(ToSessionView(session, bank, seenQuestionIds));
        });

        practice.MapPost("/sessions/{id:guid}/hint", async (Guid id, ClaimsPrincipal user,
            AppDbContext db, QuestionBankDocument bank) =>
        {
            var session = await LoadSession(db, id, UserId(user));
            if (session is null || session.CompletedAt is not null) return Results.NotFound();
            var row = CurrentQuestion(session);
            var question = PracticeQuestionSnapshots.Require(row, bank);
            if (session.Attempts.Any(attempt => attempt.QuestionId == question.Id))
                return Results.Conflict(new { message = "Hints are only available before answering." });
            if (row.HintsUsed >= question.Hints.Count)
                return Results.Ok(new { hint = (string?)null, remaining = 0 });
            var hint = question.Hints[row.HintsUsed++];
            await db.SaveChangesAsync();
            return Results.Ok(new { hint, remaining = question.Hints.Count - row.HintsUsed });
        });

        practice.MapPost("/sessions/{id:guid}/draft", async (Guid id, CodeDraftRequest request,
            ClaimsPrincipal user, AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var session = await LoadSession(db, id, UserId(user));
            if (session is null || session.CompletedAt is not null) return Results.NotFound();
            var row = CurrentQuestion(session);
            var question = PracticeQuestionSnapshots.Require(row, bank);
            if (question.Type != "write-method")
                return Results.BadRequest(new { message = "Only open-code practice saves a method draft." });
            if (session.Attempts.Any(attempt => attempt.QuestionId == question.Id))
                return Results.Conflict(new { message = "This question already has a saved response." });
            if (request.Code is null || request.Code.Length > 20000)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["code"] = ["Keep a method draft under 20,000 characters."]
                });

            row.CodeDraft = request.Code;
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });

        practice.MapPost("/sessions/{id:guid}/answer", async (Guid id, AnswerRequest request,
            ClaimsPrincipal user, AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var session = await LoadSession(db, id, userId);
            if (session is null || session.CompletedAt is not null) return Results.NotFound();
            var row = CurrentQuestion(session);
            var question = PracticeQuestionSnapshots.Require(row, bank);
            if (question.Type == "write-method")
                return Results.BadRequest(new { message = "Open-code practice is reviewed by you and is not automatically graded." });
            if (string.IsNullOrWhiteSpace(request.OptionId) || question.Options.All(option => option.Id != request.OptionId))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["optionId"] = ["Choose one of the listed options."]
                });
            if (session.Attempts.Any(attempt => attempt.QuestionId == question.Id))
                return Results.Conflict(new { message = "This question already has an answer. Continue or try a fresh variation." });

            var correct = question.CorrectOptionId == request.OptionId;
            db.PracticeAttempts.Add(new PracticeAttempt
            {
                SessionId = session.Id,
                Session = session,
                UserId = session.UserId,
                QuestionId = question.Id,
                QuestionSnapshotJson = PracticeQuestionSnapshots.Capture(question),
                QuestionType = question.Type,
                Outcome = correct ? "correct" : "incorrect",
                IsCorrect = correct,
                SubmittedOptionId = request.OptionId,
                HintsUsed = row.HintsUsed
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (IsDuplicateSessionQuestionAttempt(exception))
            {
                return Results.Conflict(new { message = "This question already has an answer. Continue or try a fresh variation." });
            }
            var seenQuestionIds = await LoadSeenQuestionIds(db, userId, EligibleVariantIds(session, question, bank), cancellationToken);
            var canRetry = !correct && HasUnseenVariant(session, question, bank, seenQuestionIds);
            return Results.Ok(new
            {
                correct,
                explanation = question.Explanation,
                referenceSolution = question.ReferenceSolution,
                canRetry,
                session = ToSessionView(session, bank, seenQuestionIds)
            });
        });

        practice.MapPost("/sessions/{id:guid}/code", async (Guid id, CodePracticeRequest request,
            ClaimsPrincipal user, AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var session = await LoadSession(db, id, userId);
            if (session is null || session.CompletedAt is not null) return Results.NotFound();
            var row = CurrentQuestion(session);
            var question = PracticeQuestionSnapshots.Require(row, bank);
            if (question.Type != "write-method")
                return Results.BadRequest(new { message = "This question expects a choice, not an open-code response." });
            if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length > 20000)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["code"] = ["Write a small attempt before opening the review. Keep it under 20,000 characters."]
                });
            if (session.Attempts.Any(attempt => attempt.QuestionId == question.Id))
                return Results.Conflict(new { message = "This response is already saved. Review it or try a fresh variation." });

            db.PracticeAttempts.Add(new PracticeAttempt
            {
                SessionId = session.Id,
                Session = session,
                UserId = session.UserId,
                QuestionId = question.Id,
                QuestionSnapshotJson = PracticeQuestionSnapshots.Capture(question),
                QuestionType = question.Type,
                Outcome = "open-response",
                IsCorrect = null,
                Submission = request.Code,
                HintsUsed = row.HintsUsed
            });
            row.CodeDraft = null;
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (IsDuplicateSessionQuestionAttempt(exception))
            {
                return Results.Conflict(new { message = "This response is already saved. Review it or try a fresh variation." });
            }
            var seenQuestionIds = await LoadSeenQuestionIds(db, userId, EligibleVariantIds(session, question, bank), cancellationToken);
            return Results.Ok(new
            {
                openResponse = true,
                codingExecutionEnabled = false,
                explanation = question.Explanation,
                referenceSolution = question.ReferenceSolution,
                reviewCriteria = question.ReviewCriteria,
                session = ToSessionView(session, bank, seenQuestionIds)
            });
        });

        practice.MapPost("/sessions/{id:guid}/review", async (Guid id, ClaimsPrincipal user,
            AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var session = await LoadSession(db, id, userId);
            if (session is null || session.CompletedAt is not null) return Results.NotFound();
            var question = PracticeQuestionSnapshots.Require(CurrentQuestion(session), bank);
            if (question.Type != "write-method") return Results.BadRequest();
            var attempt = session.Attempts.SingleOrDefault(item => item.QuestionId == question.Id && item.Outcome == "open-response");
            if (attempt is null) return Results.Conflict(new { message = "Save a draft attempt before marking its review complete." });
            attempt.ReviewedAt ??= DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            var seenQuestionIds = await LoadSeenQuestionIds(db, userId, EligibleVariantIds(session, question, bank), cancellationToken);
            return Results.Ok(new { reviewed = true, session = ToSessionView(session, bank, seenQuestionIds) });
        });

        practice.MapPost("/sessions/{id:guid}/retry", async (Guid id, ClaimsPrincipal user,
            AppDbContext db, QuestionBankDocument bank, CancellationToken cancellationToken) =>
        {
            var userId = UserId(user);
            var session = await LoadSession(db, id, userId);
            if (session is null || session.CompletedAt is not null) return Results.NotFound();
            var currentRow = CurrentQuestion(session);
            var current = PracticeQuestionSnapshots.Require(currentRow, bank);
            var previousAttempt = session.Attempts.Where(attempt => attempt.QuestionId == current.Id)
                .OrderByDescending(attempt => attempt.CreatedAt).FirstOrDefault();
            if (previousAttempt is null || (previousAttempt.Outcome == "open-response" && previousAttempt.ReviewedAt is null))
                return Results.Conflict(new { message = "Answer the question or review your code before asking for a variation." });
            if (previousAttempt.IsCorrect == true)
                return Results.Conflict(new { message = "You already solved this one. Move on to the next question." });

            var eligibleVariantIds = EligibleVariantIds(session, current, bank);
            var seenQuestionIds = await LoadSeenQuestionIds(db, userId, eligibleVariantIds, cancellationToken);
            var attemptedIds = session.Attempts.Select(attempt => attempt.QuestionId).Concat(seenQuestionIds)
                .ToHashSet(StringComparer.Ordinal);
            var alternatives = bank.Questions.Where(item => eligibleVariantIds.Contains(item.Id) && item.Id != current.Id &&
                !attemptedIds.Contains(item.Id)).ToList();
            if (alternatives.Count == 0)
                return Results.Ok(new { available = false, message = "You have tried every available variation for this concept.", session = ToSessionView(session, bank, seenQuestionIds) });

            var candidate = SessionPlanner.Select(alternatives, Array.Empty<string>(), 1).Single();
            var plannedRow = session.Questions.SingleOrDefault(row => row.QuestionId == candidate.Id && row.Id != currentRow.Id);
            if (plannedRow is not null)
            {
                db.SessionQuestions.Remove(plannedRow);
                session.Questions.Remove(plannedRow);
            }
            currentRow.QuestionId = candidate.Id;
            currentRow.QuestionSnapshotJson = PracticeQuestionSnapshots.Capture(candidate);
            currentRow.HintsUsed = 0;
            currentRow.CodeDraft = null;
            var orderedRows = session.Questions.OrderBy(row => row.Position).ToList();
            for (var position = 0; position < orderedRows.Count; position++)
                orderedRows[position].Position = position;
            session.CurrentPosition = Math.Min(session.CurrentPosition, session.Questions.Count - 1);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(new
            {
                available = true,
                message = plannedRow is null ? "A fresh variation is ready." : "A fresh variation replaced a planned card because this topic has a small pool.",
                session = ToSessionView(session, bank, seenQuestionIds)
            });
        });

        practice.MapPost("/sessions/{id:guid}/advance", async (Guid id, ClaimsPrincipal user,
            AppDbContext db, CancellationToken cancellationToken) =>
        {
            var session = await LoadSession(db, id, UserId(user));
            if (session is null) return Results.NotFound();
            if (session.CompletedAt is not null) return Results.Ok(new { completed = true });
            var question = CurrentQuestion(session);
            var attempt = session.Attempts.Where(item => item.QuestionId == question.QuestionId)
                .OrderByDescending(item => item.CreatedAt).FirstOrDefault();
            if (attempt is null || (attempt.Outcome == "open-response" && attempt.ReviewedAt is null))
                return Results.Conflict(new { message = "Finish the review before moving to the next card." });

            session.CurrentPosition++;
            if (session.CurrentPosition >= session.Questions.Count)
                session.CompletedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(new { completed = session.CompletedAt is not null });
        });
    }

    private static void MapHealth(WebApplication app)
    {
        app.MapGet("/api/health", async (AppDbContext db, CancellationToken cancellationToken) =>
        {
            try
            {
                var reachable = await db.Database.CanConnectAsync(cancellationToken);
                return reachable
                    ? Results.Ok(new { status = "ok", database = "ok" })
                    : Results.Problem("The database is unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch
            {
                return Results.Problem("The database is unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        }).AllowAnonymous().WithTags("Health");
    }

    private static bool IsActiveSessionConflict(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres &&
                postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
                postgres.ConstraintName == "IX_PracticeSessions_UserId_Active")
                return true;
        }
        return false;
    }

    private static bool IsDuplicateSessionQuestionAttempt(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres &&
                postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
                postgres.ConstraintName == "IX_PracticeAttempts_SessionId_QuestionId")
                return true;
        }
        return false;
    }

    private static string UserId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The signed-in user id is missing.");

    private static SessionQuestion CurrentQuestion(PracticeSession session) =>
        session.Questions.Single(question => question.Position == session.CurrentPosition);

    private static string[] EligibleVariantIds(
        PracticeSession session, PracticeQuestion question, QuestionBankDocument bank) =>
        bank.Questions.Where(item => item.TopicId == question.TopicId &&
                (session.Difficulty == "mixed" || item.Difficulty == question.Difficulty) &&
                item.VariantFamily == question.VariantFamily)
            .Select(item => item.Id)
            .ToArray();

    private static async Task<HashSet<string>?> LoadSeenQuestionIdsForCurrentAsync(
        AppDbContext db, string userId, PracticeSession session, QuestionBankDocument bank, CancellationToken cancellationToken)
    {
        if (session.CompletedAt is not null) return null;
        var activeRow = session.Questions.SingleOrDefault(question => question.Position == session.CurrentPosition);
        if (activeRow is null) return null;
        var question = PracticeQuestionSnapshots.Require(activeRow, bank);
        if (!session.Attempts.Any(attempt => attempt.QuestionId == question.Id)) return null;
        return await LoadSeenQuestionIds(
            db, userId, EligibleVariantIds(session, question, bank), cancellationToken);
    }

    private static bool HasUnseenVariant(
        PracticeSession session, PracticeQuestion question, QuestionBankDocument bank, IReadOnlySet<string>? seenQuestionIds = null)
    {
        var attemptedIds = session.Attempts.Select(attempt => attempt.QuestionId).ToHashSet(StringComparer.Ordinal);
        if (seenQuestionIds is not null) attemptedIds.UnionWith(seenQuestionIds);
        return EligibleVariantIds(session, question, bank)
            .Any(questionId => questionId != question.Id && !attemptedIds.Contains(questionId));
    }

    private static Task<PracticeSession?> LoadCurrentSession(AppDbContext db, string userId) =>
        db.PracticeSessions.Include(session => session.Questions).Include(session => session.Attempts)
            .Where(session => session.UserId == userId && session.CompletedAt == null)
            .OrderByDescending(session => session.StartedAt).FirstOrDefaultAsync();

    private static Task<PracticeSession?> LoadSession(AppDbContext db, Guid id, string userId) =>
        db.PracticeSessions.Include(session => session.Questions).Include(session => session.Attempts)
            .SingleOrDefaultAsync(session => session.Id == id && session.UserId == userId);

    private static async Task<HashSet<string>> LoadSeenQuestionIds(
        AppDbContext db, string userId, string[] eligibleQuestionIds, CancellationToken cancellationToken)
    {
        if (eligibleQuestionIds.Length == 0) return new HashSet<string>(StringComparer.Ordinal);
        var questionIds = await db.PracticeAttempts.AsNoTracking()
            .Where(attempt => attempt.UserId == userId && eligibleQuestionIds.Contains(attempt.QuestionId))
            .Select(attempt => attempt.QuestionId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return questionIds.ToHashSet(StringComparer.Ordinal);
    }

    private static object ToSessionView(
        PracticeSession session, QuestionBankDocument bank, IReadOnlySet<string>? seenQuestionIds = null)
    {
        var topics = JsonSerializer.Deserialize<string[]>(session.TopicIdsJson) ?? [];
        var active = session.CompletedAt is null
            ? session.Questions.SingleOrDefault(question => question.Position == session.CurrentPosition)
            : null;
        object? currentQuestion = null;
        if (active is not null)
        {
            var question = PracticeQuestionSnapshots.Require(active, bank);
            var topic = bank.Topics.Single(item => item.Id == question.TopicId);
            var attempt = session.Attempts.Where(item => item.QuestionId == question.Id)
                .OrderByDescending(item => item.CreatedAt).FirstOrDefault();
            currentQuestion = new
            {
                question.Id,
                question.TopicId,
                topicName = topic.Name,
                question.Difficulty,
                question.Type,
                question.Title,
                question.Prompt,
                question.Code,
                options = ChoiceOrderer.ForSession(question, session.Id).Select(option => new { option.Id, option.Text }),
                hintsAvailable = question.Hints.Count,
                hintsUsed = active.HintsUsed,
                hintsRevealed = question.Hints.Take(active.HintsUsed).ToArray(),
                draft = question.Type == "write-method" ? active.CodeDraft : null,
                hasResponse = attempt is not null,
                feedback = attempt is null ? null : new
                {
                    correct = attempt.IsCorrect,
                    openResponse = attempt.Outcome == "open-response",
                    reviewed = attempt.ReviewedAt is not null,
                    canRetry = attempt.IsCorrect != true && HasUnseenVariant(session, question, bank, seenQuestionIds),
                    explanation = question.Explanation,
                    referenceSolution = question.ReferenceSolution,
                    reviewCriteria = question.ReviewCriteria,
                    submittedOptionId = attempt.SubmittedOptionId,
                    submittedCode = attempt.Submission
                }
            };
        }
        return new
        {
            id = session.Id,
            bankVersion = session.BankVersion,
            session.Difficulty,
            topicIds = topics,
            position = session.CompletedAt is null ? session.CurrentPosition + 1 : session.Questions.Count,
            total = session.Questions.Count,
            completed = session.CompletedAt is not null,
            startedAt = session.StartedAt,
            completedAt = session.CompletedAt,
            currentQuestion
        };
    }

    public sealed record RegisterRequest(string? Email, string? Password);
    public sealed record LoginRequest(string? Email, string? Password);
    public sealed record StartSessionRequest(string[]? TopicIds, string? Difficulty);
    public sealed record AnswerRequest(string? OptionId);
    public sealed record CodePracticeRequest(string? Code);
    public sealed record CodeDraftRequest(string? Code);
}
