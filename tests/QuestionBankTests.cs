using System.Globalization;
using DuoLINQo.Api.QuestionBank;
using DuoLINQo.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace DuoLINQo.Api.Tests;

public sealed class QuestionBankTests
{
    private sealed record ReferenceBadge(string Code);
    private sealed record DistinctByBook(string Code, string Title);

    private sealed class TrackingDisposable : IDisposable
    {
        public bool IsDisposed { get; private set; }
        public void Dispose() => IsDisposed = true;
    }

    private static QuestionBankDocument LoadBank() => QuestionBankLoader.Load(
        Path.Combine(AppContext.BaseDirectory, "QuestionBank", "question-bank.v1.json"));

    [Fact]
    public void BankHasUniqueQuestionsAndAllCorePracticeStyles()
    {
        var bank = LoadBank();
        Assert.Matches(@"^\d+\.\d+\.\d+$", bank.BankVersion);
        Assert.Equal(bank.Questions.Count, bank.Questions.Select(question => question.Id).Distinct().Count());
        var practiceStyles = new[] { "write-method", "predict-output", "fill-blank", "fix-bug" };
        Assert.All(practiceStyles, style =>
            Assert.True(bank.Questions.Count(question => question.Type == style) >= 5, $"Expected at least five {style} questions."));
        Assert.All(bank.Questions.GroupBy(question => new { question.TopicId, question.VariantFamily }), family => Assert.True(family.Count() >= 2));
        Assert.All(bank.Questions.GroupBy(question => new { question.TopicId, question.VariantFamily, question.Difficulty }), family => Assert.True(family.Count() >= 2));
        Assert.Equal(4, bank.Topics.Count);
        foreach (var topic in bank.Topics)
            foreach (var difficulty in new[] { "easy", "medium", "hard" })
                Assert.True(bank.Questions.Count(question => question.TopicId == topic.Id && question.Difficulty == difficulty) >= 2);
    }

    [Fact]
    public void MediumLookupCardKeepsItsIdAndTestsStoredZeroSeparatelyFromMissing()
    {
        var bank = LoadBank();
        var easy = bank.Questions.Single(item => item.Id == "methods-easy-fill-try-get-price");
        var medium = bank.Questions.Single(item => item.Id == "methods-medium-fill-safe-lookup");

        Assert.Equal("fill-blank", medium.Type);
        Assert.Equal(easy.VariantFamily, medium.VariantFamily);
        Assert.Contains("price == 0m", medium.Code ?? string.Empty);
        Assert.Equal("TryGetValue", CorrectOptionText(medium));
    }

    [Fact]
    public void LinqZipVariantsPairByPositionAndStopAtTheShorterInput()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(item => item.Id == "linq-medium-fill-zip-by-position");
        var prediction = bank.Questions.Single(item => item.Id == "linq-medium-predict-zip-shorter-sequence");

        Assert.Equal("linq", fill.TopicId);
        Assert.Equal("medium", fill.Difficulty);
        Assert.Equal("fill-blank", fill.Type);
        Assert.Equal("linq-zip-position", fill.VariantFamily);
        Assert.Equal("Zip", CorrectOptionText(fill));
        Assert.Contains("Zip(values, (label, value) => (Label: label, Value: value))", fill.ReferenceSolution);
        Assert.False(fill.Hints.Any(hint => hint.Contains("Zip", StringComparison.OrdinalIgnoreCase)));

        Assert.Equal(fill.VariantFamily, prediction.VariantFamily);
        Assert.Equal("predict-output", prediction.Type);
        Assert.Equal("Ada: 8 | Lin: 6", CorrectOptionText(prediction));

        static string[] Pair(IEnumerable<string> names, IEnumerable<int> scores) =>
            names.Zip(scores, (name, score) => $"{name}: {score}").ToArray();

        Assert.Equal(new[] { "Mira: 5", "Lin: 8" },
            Pair(new[] { "Mira", "Lin", "Ada" }, new[] { 5, 8 }));
        Assert.Equal(new[] { "Ada: 8", "Lin: 6" },
            Pair(new[] { "Ada", "Lin", "Mira" }, new[] { 8, 6 }));
        Assert.Empty(Pair(Array.Empty<string>(), new[] { 8 }));
        Assert.Empty(Pair(new[] { "Ada" }, Array.Empty<int>()));
        Assert.Equal(new[] { "Ada: 0" }, Pair(new[] { "Ada" }, new[] { 0 }));
    }

    [Fact]
    public void LinqSelectManyCardsVerifyFilteringFlatteningOrderAndEmptyGroups()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(item => item.Id == "linq-medium-fill-flatten-ready-batches");
        var prediction = bank.Questions.Single(item => item.Id == "linq-medium-predict-flatten-filtered-values");

        Assert.Equal("linq", fill.TopicId);
        Assert.Equal("medium", fill.Difficulty);
        Assert.Equal("fill-blank", fill.Type);
        Assert.Equal("linq-select-many-flatten", fill.VariantFamily);
        Assert.Equal("SelectMany", CorrectOptionText(fill));
        Assert.Contains(".SelectMany(batch => batch.Values)", fill.ReferenceSolution);
        Assert.False(fill.Hints.Any(hint => hint.Contains("SelectMany", StringComparison.OrdinalIgnoreCase)));

        Assert.Equal(fill.VariantFamily, prediction.VariantFamily);
        Assert.Equal("predict-output", prediction.Type);
        Assert.Equal("3, 7", CorrectOptionText(prediction));

        var batches = new[]
        {
            (IsReady: true, Values: new[] { 2, 5 }),
            (IsReady: false, Values: new[] { 7 }),
            (IsReady: true, Values: Array.Empty<int>())
        };
        Assert.Equal(new[] { 2, 5 }, batches.Where(batch => batch.IsReady).SelectMany(batch => batch.Values).ToArray());

        var result = new[]
        {
            new[] { 2, 5 },
            Array.Empty<int>(),
            new[] { 3, 6 }
        }.SelectMany(batch => batch.Where(value => value % 2 == 0))
            .Select(value => value + 1)
            .ToArray();
        Assert.Equal(new[] { 3, 7 }, result);
    }

    [Fact]
    public void NullFallbackUsesOnlyNullAndDoesNotAssignBack()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "foundations-medium-fill-null-coalescing-fallback");

        Assert.Equal("medium", question.Difficulty);
        Assert.Equal("fill-blank", question.Type);
        Assert.Equal("foundations-null-coalescing", question.VariantFamily);
        Assert.Equal("??", CorrectOptionText(question));
        Assert.Contains("nickname ?? \"Guest\"", question.ReferenceSolution);
        Assert.False(question.Hints.Any(hint => hint.Contains("??", StringComparison.Ordinal)));

        string? nickname = null;
        var label = nickname ?? "Guest";
        Assert.Equal("Guest", label);
        Assert.Null(nickname);

        string? emptyNickname = string.Empty;
        Assert.Equal(string.Empty, emptyNickname ?? "Guest");
    }

    [Fact]
    public void HardNullableFallbackPreservesAStoredZero()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(item => item.Id == "foundations-hard-fill-nullable-value-fallback");
        var prediction = bank.Questions.Single(item => item.Id == "foundations-hard-predict-nullable-value-fallback");

        Assert.Equal("hard", fill.Difficulty);
        Assert.Equal("fill-blank", fill.Type);
        Assert.Equal("foundations-null-coalescing", fill.VariantFamily);
        Assert.Equal(fill.VariantFamily, prediction.VariantFamily);
        Assert.Equal("?? 5", CorrectOptionText(fill));
        Assert.Equal("5, then 0", CorrectOptionText(prediction));
        Assert.False(fill.Hints.Any(hint => hint.Contains("??", StringComparison.Ordinal)));
        Assert.False(prediction.Hints.Any(hint => hint.Contains("??", StringComparison.Ordinal)));

        static int EffectiveBatchSize(int? requested) => requested ?? 5;
        Assert.Equal(5, EffectiveBatchSize(null));
        Assert.Equal(0, EffectiveBatchSize(0));
        Assert.Equal(3, EffectiveBatchSize(3));
    }

    [Fact]
    public void FoundationsInterpolationCanBeRepairedByEnablingInterpolation()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "foundations-easy-fix-interpolation-marker");
        var prediction = bank.Questions.Single(item => item.Id == "foundations-easy-predict-interpolation");

        Assert.Equal("string-interpolation", question.VariantFamily);
        Assert.Equal(question.VariantFamily, prediction.VariantFamily);
        Assert.Equal("fix-bug", question.Type);
        Assert.Equal("Add $ before the opening quote.", CorrectOptionText(question));
        Assert.Equal("Console.WriteLine($\"{language}: {minutes + 1} minute rounds\");", question.ReferenceSolution);

        var language = "C#";
        var minutes = 5;
        Assert.Equal("C#: 6 minute rounds", $"{language}: {minutes + 1} minute rounds");
    }

    [Fact]
    public void FoundationsAverageRepairPreservesFractionsAndAvoidsIntegerOverflow()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "foundations-easy-fix-safe-average");
        var prediction = bank.Questions.Single(item => item.Id == "foundations-easy-predict-integer-average");

        Assert.Equal("fix-bug", question.Type);
        Assert.Equal("safe-average", question.VariantFamily);
        Assert.Equal(question.VariantFamily, prediction.VariantFamily);
        Assert.Equal("a", question.CorrectOptionId);
        Assert.Equal("static double Average(int[] values) => values.Sum(value => (double)value) / values.Length;",
            CorrectOptionText(question));
        Assert.Equal(CorrectOptionText(question), question.ReferenceSolution);

        var fractional = new[] { 1, 2 };
        Assert.Equal(1, fractional.Sum() / fractional.Length);
        Assert.Equal(1.5d, fractional.Sum(value => (double)value) / fractional.Length);

        var large = new[] { int.MaxValue, int.MaxValue };
        Assert.Throws<OverflowException>(() => large.Sum());
        Assert.Equal((double)int.MaxValue, large.Sum(value => (double)value) / large.Length);
    }

    [Fact]
    public void FoundationsConditionalsTeachTheInclusiveThreshold()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(question => question.Id == "foundations-easy-predict-branch-boundary");
        var correction = bank.Questions.Single(question => question.Id == "foundations-easy-fix-inclusive-branch-boundary");

        Assert.Equal("foundations-conditional-branch", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, correction.VariantFamily);
        Assert.Equal("predict-output", prediction.Type);
        Assert.Equal("fix-bug", correction.Type);
        Assert.Equal("pass", prediction.Options.Single(option => option.Id == prediction.CorrectOptionId).Text);
        Assert.Equal("Use score >= 7.", correction.Options.Single(option => option.Id == correction.CorrectOptionId).Text);
        Assert.Contains("equal to the threshold 7", prediction.ReferenceSolution);
        Assert.Contains("true for 7 and 8, and false for 6", correction.ReferenceSolution);

        static bool Passes(int score) => score >= 7;
        Assert.False(Passes(6));
        Assert.True(Passes(7));
        Assert.True(Passes(8));
    }

    [Fact]
    public void LinqDistinctQuestionsCountRepeatedValuesOnceWithoutChangingTheSource()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-easy-predict-distinct-count");
        var repair = bank.Questions.Single(item => item.Id == "linq-easy-fix-distinct-count");

        Assert.Equal("linq-distinct-values", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("3", prediction.Options.Single(option => option.Id == prediction.CorrectOptionId).Text);
        Assert.Equal("codes.Distinct().Count()", repair.Options.Single(option => option.Id == repair.CorrectOptionId).Text);

        var labels = new[] { "maple", "pine", "maple", "birch" };
        Assert.Equal(3, labels.Distinct().Count());
        Assert.Equal(new[] { "maple", "pine", "maple", "birch" }, labels);
        Assert.Equal(0, Array.Empty<string>().Distinct().Count());
        Assert.Equal(1, new[] { "maple", "maple" }.Distinct().Count());
        Assert.Equal(2, new[] { "Maple", "maple" }.Distinct().Count());
    }

    [Fact]
    public void LinqSumQuestionsAddValuesIncludingNegativeAndEmptyInputs()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-easy-predict-sum-mixed-values");
        var repair = bank.Questions.Single(item => item.Id == "linq-easy-fix-sum-count");

        Assert.Equal("linq-sum-values", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("7", prediction.Options.Single(option => option.Id == prediction.CorrectOptionId).Text);
        Assert.Equal("return values.Sum();", repair.Options.Single(option => option.Id == repair.CorrectOptionId).Text);

        var values = new[] { 4, -2, 5 };
        Assert.Equal(7, values.Sum());
        Assert.Equal(new[] { 4, -2, 5 }, values);
        Assert.Equal(0, Array.Empty<int>().Sum());
        Assert.Equal(-9, new[] { -4, -5 }.Sum());
    }

    [Fact]
    public void LinqHardSnapshotVariantsVerifySafeMutation()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-hard-predict-snapshot-remove-matches");
        var fill = bank.Questions.Single(item => item.Id == "linq-hard-fill-materialize-matches");
        var firstFix = bank.Questions.Single(item => item.Id == "linq-hard-fix-lazy-filter");
        var secondFix = bank.Questions.Single(item => item.Id == "linq-hard-fix-materialized-snapshot");

        Assert.Equal("materialize-before-mutation", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, fill.VariantFamily);
        Assert.Equal(prediction.VariantFamily, firstFix.VariantFamily);
        Assert.Equal(prediction.VariantFamily, secondFix.VariantFamily);
        Assert.Equal("predict-output", prediction.Type);
        Assert.Equal("fill-blank", fill.Type);
        Assert.Equal("3, 5", CorrectOptionText(prediction));
        Assert.Equal("ToList", CorrectOptionText(fill));
        Assert.False(fill.Hints.Any(hint => hint.Contains("ToList", StringComparison.OrdinalIgnoreCase)));

        var values = new List<int> { 2, 3, 4, 5, 6 };
        var matching = values.Where(value => value % 2 == 0).ToList();
        foreach (var value in matching) values.Remove(value);
        Assert.Equal(new[] { 2, 4, 6 }, matching);
        Assert.Equal(new[] { 3, 5 }, values);

        var emptyValues = new List<int>();
        var emptySnapshot = emptyValues.Where(value => value % 2 == 0).ToList();
        foreach (var value in emptySnapshot) emptyValues.Remove(value);
        Assert.Empty(emptyValues);
    }

    [Fact]
    public void LinqGroupingCountsMembersWithoutCountingTheSource()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-medium-predict-group-count");
        var repair = bank.Questions.Single(item => item.Id == "linq-medium-fix-group-count-source");
        var hardPrediction = bank.Questions.Single(item => item.Id == "linq-hard-predict-grouped-team-totals");
        var hardWrite = bank.Questions.Single(item => item.Id == "linq-hard-write-grouped-team-totals");
        var hardFillCount = bank.Questions.Single(item => item.Id == "linq-hard-fill-group-count");
        var hardFillPoints = bank.Questions.Single(item => item.Id == "linq-hard-fill-group-points");

        Assert.Equal("linq-grouped-aggregates", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("3", prediction.Options.Single(option => option.Id == prediction.CorrectOptionId).Text);
        Assert.Equal("Count = group.Count()", repair.Options.Single(option => option.Id == repair.CorrectOptionId).Text);

        Assert.Equal(prediction.VariantFamily, hardPrediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, hardWrite.VariantFamily);
        Assert.Equal(prediction.VariantFamily, hardFillCount.VariantFamily);
        Assert.Equal(prediction.VariantFamily, hardFillPoints.VariantFamily);
        Assert.Equal("hard", hardPrediction.Difficulty);
        Assert.Equal("hard", hardWrite.Difficulty);
        Assert.Equal("predict-output", hardPrediction.Type);
        Assert.Equal("write-method", hardWrite.Type);
        Assert.Equal("Lions: 3, Orcas: 9", CorrectOptionText(hardPrediction));
        Assert.Contains("GroupBy(submission => submission.Team)", hardWrite.ReferenceSolution);
        Assert.Contains("group.Sum(submission => submission.Points)", hardWrite.ReferenceSolution);

        var labels = new[] { "pear", "plum", "pear", "pear", "plum" };
        var counts = labels.GroupBy(label => label).ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(3, counts["pear"]);
        Assert.Equal(2, counts["plum"]);
        Assert.Equal(new[] { "pear", "plum", "pear", "pear", "plum" }, labels);
        Assert.Empty(Array.Empty<string>().GroupBy(label => label));

        var submissions = new[]
        {
            (Team: "Orcas", Points: 4),
            (Team: "Lions", Points: 3),
            (Team: "Orcas", Points: 5)
        };
        var totals = PointsPerTeam(submissions);
        Assert.Equal("Lions: 3, Orcas: 9", FormatTeamTotals(totals, ": ", ", "));
        Assert.Equal(hardWrite.ReferenceCases.Single(testCase => testCase.Name == "duplicate team").Expected, FormatTeamTotals(totals, "=", ";"));
        var emptyTotals = PointsPerTeam(Array.Empty<(string Team, int Points)>());
        Assert.Equal(hardWrite.ReferenceCases.Single(testCase => testCase.Name == "empty input").Expected, FormatTeamTotals(emptyTotals, "=", ";"));

        static Dictionary<string, int> PointsPerTeam(IEnumerable<(string Team, int Points)> values) =>
            values.GroupBy(item => item.Team).ToDictionary(group => group.Key, group => group.Sum(item => item.Points));

        static string FormatTeamTotals(IReadOnlyDictionary<string, int> totals, string separator, string itemSeparator) =>
            totals.Count == 0
                ? "(empty)"
                : string.Join(itemSeparator, totals.OrderBy(item => item.Key).Select(item => $"{item.Key}{separator}{item.Value}"));
    }

    [Fact]
    public void AnyQuestionsCoverEmptySourcesAndBooleanResults()
    {
        var bank = LoadBank();
        var empty = bank.Questions.Single(item => item.Id == "linq-easy-fill-any-empty-sequence");
        var fix = bank.Questions.Single(item => item.Id == "linq-easy-fix-any-boolean");

        Assert.Equal("linq-any-predicate", empty.VariantFamily);
        Assert.Equal("Any", empty.Options.Single(option => option.Id == empty.CorrectOptionId).Text);
        Assert.False(Array.Empty<int>().Any(number => number > 0));

        Assert.Equal(empty.VariantFamily, fix.VariantFamily);
        Assert.Equal("Replace Where with Any.", fix.Options.Single(option => option.Id == fix.CorrectOptionId).Text);
        var tickets = new[] { true, false };
        Assert.True(tickets.Any(ticketIsOpen => ticketIsOpen));
        Assert.False(Array.Empty<bool>().Any(ticketIsOpen => ticketIsOpen));
    }

    [Fact]
    public void EnumerableContractAcceptsArraysAndListsAndHandlesEmptySequences()
    {
        var bank = LoadBank();
        var method = bank.Questions.Single(item => item.Id == "interfaces-easy-write-count-positive-enumerable");
        var objective = bank.Questions.Single(item => item.Id == "interfaces-easy-predict-enumerable-array-and-list");

        Assert.Equal("interface-enumeration-contract", method.VariantFamily);
        Assert.Equal(method.VariantFamily, objective.VariantFamily);
        Assert.Equal("2", method.ReferenceCases.Single(item => item.Name == "mixed values").Expected);
        Assert.Equal("0", method.ReferenceCases.Single(item => item.Name == "empty sequence").Expected);
        Assert.Equal("1, then 2", CorrectOptionText(objective));

        Assert.Equal(1, CountPositive(new[] { 3, -2, 0 }));
        Assert.Equal(2, CountPositive(new List<int> { 5, 1, -1 }));
        Assert.Equal(0, CountPositive(Array.Empty<int>()));
        Assert.Equal(0, CountPositive(new List<int> { 0, -3 }));

        static int CountPositive(IEnumerable<int> values)
        {
            var count = 0;
            foreach (var value in values)
                if (value > 0) count++;
            return count;
        }
    }

    [Fact]
    public void ReadOnlyCollectionContractsExposeCountAndIndexedReads()
    {
        var bank = LoadBank();
        var indexed = bank.Questions.Single(item => item.Id == "interfaces-medium-fill-readonly-list");
        var counted = bank.Questions.Single(item => item.Id == "interfaces-medium-predict-readonly-count");

        Assert.Equal("IReadOnlyList", indexed.Options.Single(option => option.Id == indexed.CorrectOptionId).Text);
        IReadOnlyList<string> names = new List<string> { "Mira", "Ada" };
        Assert.Equal(2, names.Count);
        Assert.Equal("Ada", names[1]);

        Assert.Equal("3", counted.Options.Single(option => option.Id == counted.CorrectOptionId).Text);
        IReadOnlyCollection<int> points = new List<int> { 4, 9, 12 };
        Assert.Equal(3, points.Count);
    }

    [Fact]
    public void ObjectiveChoicesAreStableWithinARoundAndBalancedAcrossRounds()
    {
        var questions = LoadBank().Questions.Where(question => question.Options.Count > 0).ToArray();
        var sessions = Enumerable.Range(1, 128)
            .Select(index => Guid.ParseExact(index.ToString("x32", CultureInfo.InvariantCulture), "N"))
            .ToArray();
        var firstQuestion = questions[0];
        var firstOrder = ChoiceOrderer.ForSession(firstQuestion, sessions[0]).Select(option => option.Id).ToArray();
        var repeatedOrder = ChoiceOrderer.ForSession(firstQuestion, sessions[0]).Select(option => option.Id).ToArray();
        Assert.Equal(firstOrder, repeatedOrder);

        var correctPositions = new int[3];
        foreach (var question in questions)
        {
            Assert.Equal(3, question.Options.Count);
            foreach (var sessionId in sessions)
            {
                var ordered = ChoiceOrderer.ForSession(question, sessionId);
                Assert.Equal(question.Options.Count, ordered.Count);
                var correctPosition = ordered.Select((option, index) => (option, index))
                    .Single(item => item.option.Id == question.CorrectOptionId).index;
                correctPositions[correctPosition]++;
            }
        }

        var sampleCount = questions.Length * sessions.Length;
        Assert.All(correctPositions, count => Assert.InRange(count, sampleCount * 28 / 100, sampleCount * 39 / 100));
    }

    [Fact]
    public void HashSetAddReportsDuplicatesAndKeepsFirstOccurrencesInOrder()
    {
        var bank = LoadBank();
        var duplicate = bank.Questions.Single(item => item.Id == "methods-medium-predict-hashset-duplicate");
        var firstSeen = bank.Questions.Single(item => item.Id == "methods-medium-fill-hashset-first-name");

        Assert.Equal("False: 1", duplicate.Options.Single(option => option.Id == duplicate.CorrectOptionId).Text);
        var names = new HashSet<string>(StringComparer.Ordinal) { "Ada" };
        Assert.False(names.Add("Ada"));
        Assert.Equal(1, names.Count);

        Assert.Equal("Add", firstSeen.Options.Single(option => option.Id == firstSeen.CorrectOptionId).Text);
        var values = new[] { "Ada", "Mira", "Ada", "Lin" };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var value in values)
            if (seen.Add(value)) result.Add(value);
        Assert.Equal(new[] { "Ada", "Mira", "Lin" }, result);
    }

    [Fact]
    public void FoundationsMediumReverseIndexRemovalHandlesAdjacentAndEmptyLists()
    {
        var bank = LoadBank();
        var method = bank.Questions.Single(item => item.Id == "foundations-medium-write-remove-negatives-backward");
        var repair = bank.Questions.Single(item => item.Id == "foundations-medium-fix-remove-matching-values");

        Assert.Equal("write-method", method.Type);
        Assert.Equal(repair.VariantFamily, method.VariantFamily);
        Assert.Equal(new[] { "[3,0,5]", "[4]", "[]", "[0,3,7]", "[]" },
            method.ReferenceCases.Select(testCase => testCase.Expected).ToArray());

        var mixed = new List<int> { 3, -1, -2, 0, 5 };
        RemoveNegatives(mixed);
        Assert.Equal(new[] { 3, 0, 5 }, mixed);

        var adjacent = new List<int> { -1, -2, 4, -3 };
        RemoveNegatives(adjacent);
        Assert.Equal(new[] { 4 }, adjacent);

        var allNegative = new List<int> { -4, -1, -4 };
        RemoveNegatives(allNegative);
        Assert.Empty(allNegative);

        var noMatches = new List<int> { 0, 3, 7 };
        RemoveNegatives(noMatches);
        Assert.Equal(new[] { 0, 3, 7 }, noMatches);

        var empty = new List<int>();
        RemoveNegatives(empty);
        Assert.Empty(empty);

        static void RemoveNegatives(List<int> values)
        {
            for (var i = values.Count - 1; i >= 0; i--)
                if (values[i] < 0) values.RemoveAt(i);
        }
    }

    [Fact]
    public void HashSetMethodReturnsEachNameOnceInFirstSeenOrder()
    {
        var bank = LoadBank();
        var method = bank.Questions.Single(item => item.Id == "methods-medium-write-first-seen-names");
        var fill = bank.Questions.Single(item => item.Id == "methods-medium-fill-hashset-first-name");

        Assert.Equal("write-method", method.Type);
        Assert.Equal(fill.VariantFamily, method.VariantFamily);
        Assert.Equal(new[] { "[Ada, Mira, Lin]", "[]", "[Mira]", "[Lin, Ada, Mira]" },
            method.ReferenceCases.Select(testCase => testCase.Expected).ToArray());

        var source = new[] { "Ada", "Mira", "Ada", "Lin" };
        Assert.Equal(new[] { "Ada", "Mira", "Lin" }, FirstSeenNames(source));
        Assert.Equal(new[] { "Ada", "Mira", "Ada", "Lin" }, source);
        Assert.Empty(FirstSeenNames(Array.Empty<string>()));
        Assert.Equal(new[] { "Mira" }, FirstSeenNames(new[] { "Mira", "Mira", "Mira" }));
        Assert.Equal(new[] { "Lin", "Ada", "Mira" }, FirstSeenNames(new[] { "Lin", "Ada", "Mira" }));

        static IReadOnlyList<string> FirstSeenNames(IEnumerable<string> names)
        {
            var seen = new HashSet<string>();
            var result = new List<string>();
            foreach (var name in names)
                if (seen.Add(name)) result.Add(name);
            return result;
        }
    }

    [Fact]
    public void LengthMinusOneVariantReturnsTheLastItemForTypicalAndSingleItemArrays()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "foundations-easy-predict-index-from-length");
        var colors = new[] { "red", "amber", "teal", "violet" };
        var singleColor = new[] { "violet" };

        Assert.Equal("c", question.CorrectOptionId);
        Assert.Equal("violet", question.Options.Single(option => option.Id == question.CorrectOptionId).Text);
        Assert.Equal("violet", colors[colors.Length - 1]);
        Assert.Equal("violet", singleColor[singleColor.Length - 1]);
    }

    [Fact]
    public void RemainderAndParityCardsMatchPositiveAndNegativeCSharpReferences()
    {
        var bank = LoadBank();
        var remainder = bank.Questions.Single(item => item.Id == "foundations-easy-fill-remainder");
        var parity = bank.Questions.Single(item => item.Id == "foundations-easy-fix-negative-parity");

        Assert.Equal("foundations-integer-remainder", remainder.VariantFamily);
        Assert.Equal(remainder.VariantFamily, parity.VariantFamily);
        Assert.Equal("%", CorrectOptionText(remainder));
        Assert.Equal(2, 17 % 5);

        Assert.Equal("zero-remainder", parity.CorrectOptionId);
        Assert.Equal("value % 2 == 0", CorrectOptionText(parity));
        Assert.Equal(-1, -5 % 2);
        Assert.Equal(1, 5 % 2);
        Assert.True(IsEven(-6));
        Assert.False(IsEven(-5));
        Assert.True(IsEven(4));
        Assert.False(IsEven(5));

        static bool IsEven(int value) => value % 2 == 0;
    }

    [Fact]
    public void EscapedBracesRemainVisibleAroundAnInterpolatedValue()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "foundations-easy-predict-escaped-interpolation-braces");
        var count = 3;

        Assert.Equal("b", question.CorrectOptionId);
        Assert.Equal("{3} files", question.Options.Single(option => option.Id == question.CorrectOptionId).Text);
        Assert.Equal("{3} files", $"{{{count}}} files");
        Assert.Equal("{}", $"{{}}");
    }

    [Fact]
    public void LinqAllReferenceCoversEmptyInputAndAnExplicitNonEmptyContract()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-easy-predict-all-empty-sequence");
        var repair = bank.Questions.Single(item => item.Id == "linq-easy-fix-all-requires-values");

        Assert.Equal("linq-all-nonempty-validation", prediction.VariantFamily);
        Assert.Equal("predict-output", prediction.Type);
        Assert.Equal("True", CorrectOptionText(prediction));
        Assert.Contains("empty sequence", prediction.ReferenceSolution, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("fix-bug", repair.Type);
        Assert.Equal("return values.Count > 0 && values.All(value => value > 0);", CorrectOptionText(repair));
        Assert.Contains("values.Count > 0 && values.All", repair.ReferenceSolution);
        Assert.False(repair.Hints.Any(hint => hint.Contains(".All(", StringComparison.Ordinal) ||
            hint.Contains("&&", StringComparison.Ordinal) || hint.Contains("Count", StringComparison.Ordinal)));

        Assert.True(Array.Empty<int>().All(value => value > 0));
        Assert.True(new[] { 2, 4 }.All(value => value > 0));
        Assert.False(new[] { 2, 0 }.All(value => value > 0));

        static bool HasOnlyPositiveNumbers(IReadOnlyList<int> values) =>
            values.Count > 0 && values.All(value => value > 0);

        Assert.False(HasOnlyPositiveNumbers(Array.Empty<int>()));
        Assert.True(HasOnlyPositiveNumbers(new[] { 2, 4 }));
        Assert.False(HasOnlyPositiveNumbers(new[] { 2, 0 }));
    }

    [Fact]
    public void LinqAnyAndCountReferenceCasesHandleBoundariesAndEmptySequences()
    {
        var bank = LoadBank();
        var anyQuestion = bank.Questions.Single(item => item.Id == "linq-easy-predict-any-boundary");
        var countQuestion = bank.Questions.Single(item => item.Id == "linq-easy-predict-count-boundary");
        var countFix = bank.Questions.Single(item => item.Id == "linq-easy-fix-count-matches");

        Assert.Equal("a", anyQuestion.CorrectOptionId);
        Assert.Equal("True", anyQuestion.Options.Single(option => option.Id == anyQuestion.CorrectOptionId).Text);
        Assert.True(new[] { "elm", "maple", "willow" }.Any(word => word.Length > 5));
        Assert.False(new[] { "elm", "maple" }.Any(word => word.Length > 5));
        Assert.False(Array.Empty<string>().Any(word => word.Length > 5));

        Assert.Equal("b", countQuestion.CorrectOptionId);
        Assert.Equal("2", countQuestion.Options.Single(option => option.Id == countQuestion.CorrectOptionId).Text);
        Assert.Equal(2, new[] { 2, 5, 8, 11 }.Count(value => value > 5));
        Assert.Equal(0, new[] { 2, 5 }.Count(value => value > 5));
        Assert.Equal(0, Array.Empty<int>().Count(value => value > 5));
        Assert.Equal("fix-bug", countFix.Type);
        Assert.Equal("linq-count-predicate", countFix.VariantFamily);
        Assert.Contains("values.Count(value => value > 5)", countFix.ReferenceSolution);
        Assert.Equal(2, new[] { 2, 5, 8, 11 }.Count(value => value > 5));
        Assert.Equal(0, new[] { 2, 5 }.Count(value => value > 5));
        Assert.Equal(2, new[] { 6, 8 }.Count(value => value > 5));
        Assert.Equal(0, Array.Empty<int>().Count(value => value > 5));
    }

    [Fact]
    public void LinqWarmupBoundaryAndFilterMethodReferencesHandleEdgeCases()
    {
        var bank = LoadBank();
        var inclusive = bank.Questions.Single(item => item.Id == "linq-easy-predict-inclusive-threshold");
        var inclusiveFix = bank.Questions.Single(item => item.Id == "linq-easy-fix-inclusive-threshold");
        var positive = bank.Questions.Single(item => item.Id == "linq-easy-write-positive-values");
        var longWords = bank.Questions.Single(item => item.Id == "linq-easy-write-long-words");

        Assert.Equal("5, 7", CorrectOptionText(inclusive));
        Assert.Contains(">=", CorrectOptionText(inclusiveFix));
        var passing = new[] { 3, 5, 7 }.Where(score => score >= 5).ToArray();
        var above = new[] { 3, 5, 7 }.Where(score => score > 5).ToArray();
        Assert.Equal(new[] { 5, 7 }, passing);
        Assert.Equal(new[] { 7 }, above);

        Assert.Equal("write-method", positive.Type);
        var source = new[] { -2, 0, 4 };
        Assert.Equal(new[] { 4 }, source.Where(value => value > 0).ToArray());
        Assert.Equal(new[] { -2, 0, 4 }, source);
        Assert.Empty(Array.Empty<int>().Where(value => value > 0));

        Assert.Equal("write-method", longWords.Type);
        var words = new[] { "oak", "maple", "elm" };
        Assert.Equal(new[] { "maple" }, words.Where(word => word.Length > 3).ToArray());
        Assert.Empty(Array.Empty<string>().Where(word => word.Length > 3));
        Assert.Equal(new[] { "cedar" }, new[] { "elm", "cedar" }.Where(word => word.Length > 3).ToArray());
    }

    [Fact]
    public void LinqMediumMethodFiltersBeforeTakingAndPreservesSourceOrder()
    {
        var bank = LoadBank();
        var method = bank.Questions.Single(item => item.Id == "linq-medium-write-first-two-above");
        var prediction = bank.Questions.Single(item => item.Id == "linq-medium-predict-filter-then-take");
        var fill = bank.Questions.Single(item => item.Id == "linq-medium-fill-take-after-filter");

        Assert.Equal("write-method", method.Type);
        Assert.Equal(prediction.VariantFamily, method.VariantFamily);
        Assert.Equal(fill.VariantFamily, method.VariantFamily);
        Assert.Equal(new[] { "[9,7]", "[10,9]", "[7]", "[]", "[]" },
            method.ReferenceCases.Select(testCase => testCase.Expected).ToArray());

        var values = new[] { 4, 8, 6, 11, 10 };
        Assert.Equal(new[] { 9, 7 }, FirstTwoAbovePlusOne(values, 5));
        Assert.Equal(new[] { 4, 8, 6, 11, 10 }, values);
        Assert.Equal(new[] { 10, 9 }, FirstTwoAbovePlusOne(new[] { 9, 5, 8, 12 }, 5));
        Assert.Equal(new[] { 7 }, FirstTwoAbovePlusOne(new[] { 5, 6 }, 5));
        Assert.Empty(FirstTwoAbovePlusOne(new[] { 2, 5 }, 5));
        Assert.Empty(FirstTwoAbovePlusOne(Array.Empty<int>(), 5));

        static int[] FirstTwoAbovePlusOne(IEnumerable<int> source, int minimum) =>
            source.Where(value => value > minimum).Take(2).Select(value => value + 1).ToArray();
    }

    [Fact]
    public void LinqWhereSelectMethodCombinesFilteringAndProjectionWithBoundaries()
    {
        var bank = LoadBank();
        var method = bank.Questions.Single(item => item.Id == "linq-easy-write-double-above");
        var prediction = bank.Questions.Single(item => item.Id == "linq-easy-predict-over-five");

        Assert.Equal("write-method", method.Type);
        Assert.Equal("linq-where-select", method.VariantFamily);
        Assert.Equal(method.VariantFamily, prediction.VariantFamily);
        Assert.Equal(4, method.ReferenceCases.Count);
        Assert.Equal(new[] { "[16,22]", "[]", "[18,12]", "[]" },
            method.ReferenceCases.Select(testCase => testCase.Expected).ToArray());

        var mixed = new[] { 2, 5, 8, 11 };
        Assert.Equal(new[] { 16, 22 }, DoubleAbove(mixed, 5).ToArray());
        Assert.Equal(new[] { 2, 5, 8, 11 }, mixed);
        Assert.Empty(DoubleAbove(new[] { 5 }, 5));
        var ordered = new[] { 9, 6 };
        Assert.Equal(new[] { 18, 12 }, DoubleAbove(ordered, 5).ToArray());
        Assert.Equal(new[] { 9, 6 }, ordered);
        Assert.Empty(DoubleAbove(Array.Empty<int>(), 5));

        static IEnumerable<int> DoubleAbove(IEnumerable<int> values, int minimum) =>
            values.Where(value => value > minimum).Select(value => value * 2);
    }

    [Fact]
    public void DisposableInterfaceCardsCoverScopeExitReturnsAndExceptions()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "interfaces-medium-predict-using-disposal");
        var repair = bank.Questions.Single(item => item.Id == "interfaces-medium-fix-using-all-exits");

        Assert.Equal("interface-disposable-lifetime", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("False, False, True", CorrectOptionText(prediction));
        Assert.Contains("using (resource)", CorrectOptionText(repair));

        var tracked = new TrackingDisposable();
        var observed = new List<bool> { tracked.IsDisposed };
        using (tracked)
            observed.Add(tracked.IsDisposed);
        observed.Add(tracked.IsDisposed);
        Assert.Equal(new[] { false, false, true }, observed);

        var noValue = new TrackingDisposable();
        Assert.False(ProcessOwnedResource(noValue, false, () => throw new InvalidOperationException()));
        Assert.True(noValue.IsDisposed);

        var completed = new TrackingDisposable();
        Assert.True(ProcessOwnedResource(completed, true, () => { }));
        Assert.True(completed.IsDisposed);

        var failed = new TrackingDisposable();
        Assert.Throws<InvalidOperationException>(() =>
            ProcessOwnedResource(failed, true, () => throw new InvalidOperationException()));
        Assert.True(failed.IsDisposed);
        Assert.Equal(3, repair.ReferenceCases.Count);
    }

    [Fact]
    public void MediumMutableCollectionCardsUseTheWritableContract()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "interfaces-medium-predict-mutable-collection-add");
        var repair = bank.Questions.Single(item => item.Id == "interfaces-medium-fix-mutable-collection-contract");

        Assert.Equal("interface-mutable-collection-contract", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("2", CorrectOptionText(prediction));
        Assert.Equal("ICollection<string>", CorrectOptionText(repair));

        ICollection<string> tags = new List<string> { "new" };
        tags.Add("featured");
        Assert.Equal(2, tags.Count);
        Assert.Equal(new[] { "new", "featured" }, tags);

        ICollection<string> emptyTags = new List<string>();
        emptyTags.Add("sale");
        Assert.Equal(1, emptyTags.Count);
        Assert.Equal(new[] { "sale" }, emptyTags);
        Assert.Equal(new[] { "2", "1", "3" }, prediction.ReferenceCases.Select(testCase => testCase.Expected));
    }

    [Fact]
    public void EasyIntegerParsingCardsCoverMalformedAndBoundaryValues()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "foundations-easy-predict-safe-integer-parse");
        var repair = bank.Questions.Single(item => item.Id == "foundations-easy-fix-safe-integer-parse");

        Assert.Equal("foundations-safe-integer-parsing", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("18, invalid, invalid, -2147483648", CorrectOptionText(prediction));
        Assert.Equal("int.TryParse(input, out var value) ? value : 0", CorrectOptionText(repair));

        foreach (var sample in prediction.ReferenceCases)
        {
            var actual = int.TryParse(sample.Input, out var value)
                ? value.ToString(CultureInfo.InvariantCulture)
                : "invalid";
            Assert.Equal(sample.Expected, actual);
        }

        foreach (var sample in repair.ReferenceCases)
            Assert.Equal(sample.Expected, ParseIntegerOrZero(sample.Input).ToString(CultureInfo.InvariantCulture));

        Assert.Equal(0, ParseIntegerOrZero(""));
        Assert.Equal(0, ParseIntegerOrZero(" "));
        Assert.Equal(int.MaxValue, ParseIntegerOrZero("2147483647"));
        Assert.Equal(int.MinValue, ParseIntegerOrZero("-2147483648"));
    }

    [Fact]
    public void LinqDistinctByUsesOnlyTheSelectedKey()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-medium-predict-distinct-by-code");
        var repair = bank.Questions.Single(item => item.Id == "linq-medium-fix-distinct-by-key");

        Assert.Equal("linq-distinct-values", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("2", prediction.Options.Single(option => option.Id == prediction.CorrectOptionId).Text);
        Assert.Equal("books.DistinctBy(book => book.Code)", repair.Options.Single(option => option.Id == repair.CorrectOptionId).Text);

        var books = new[]
        {
            new DistinctByBook("A1", "LINQ"),
            new DistinctByBook("A1", "LINQ guide"),
            new DistinctByBook("B2", "C#")
        };
        Assert.Equal(3, books.Distinct().Count());
        Assert.Equal(2, books.DistinctBy(book => book.Code).Count());
        Assert.Equal(0, Array.Empty<DistinctByBook>().DistinctBy(book => book.Code).Count());
        Assert.Equal(new[]
        {
            new DistinctByBook("A1", "LINQ"),
            new DistinctByBook("A1", "LINQ guide"),
            new DistinctByBook("B2", "C#")
        }, books);
    }

    [Fact]
    public void LinqDeferredQueriesObserveChangesUntilMaterialized()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(question => question.Id == "linq-medium-predict-deferred-where");
        var correction = bank.Questions.Single(question => question.Id == "linq-medium-fix-materialized-where");

        Assert.Equal("linq-deferred-execution", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, correction.VariantFamily);
        Assert.Equal("2, 3", prediction.Options.Single(option => option.Id == prediction.CorrectOptionId).Text);
        Assert.Equal("Materialize with ToList() before adding 7.", correction.Options.Single(option => option.Id == correction.CorrectOptionId).Text);
        Assert.DoesNotContain("ToList", string.Join(" ", correction.Hints));

        var values = new List<int> { 1, 2 };
        var deferred = values.Where(value => value > 1);
        values.Add(3);
        Assert.Equal(new[] { 2, 3 }, deferred);

        var snapshot = values.Where(value => value > 1).ToList();
        values.Add(4);
        Assert.Equal(new[] { 2, 3 }, snapshot);
    }

    [Fact]
    public void LinqSelectManyVariantsFlattenNestedSequencesInOrder()
    {
        var bank = LoadBank();
        var tags = bank.Questions.Single(item => item.Id == "linq-medium-write-flatten-tags");
        var scores = bank.Questions.Single(item => item.Id == "linq-medium-write-flatten-scores");

        Assert.Equal("linq-select-many-flatten", tags.VariantFamily);
        Assert.Contains("SelectMany", tags.ReferenceSolution);
        Assert.Equal(3, tags.ReferenceCases.Count);
        Assert.Equal("linq-select-many-flatten", scores.VariantFamily);
        Assert.Contains("SelectMany", scores.ReferenceSolution);
        Assert.Equal(3, scores.ReferenceCases.Count);

        var tagGroups = new[] { Array.Empty<string>(), new[] { "LINQ", "C#" }, new[] { "API" } };
        Assert.Equal(new[] { "LINQ", "C#", "API" }, tagGroups.SelectMany(group => group).ToArray());
        Assert.Empty(Array.Empty<string[]>().SelectMany(group => group));

        var scoresByStudent = new[] { new[] { 6, 9 }, Array.Empty<int>(), new[] { 8 } };
        Assert.Equal(new[] { 6, 9, 8 }, scoresByStudent.SelectMany(scores => scores).ToArray());
        Assert.Empty(Array.Empty<int[]>().SelectMany(scores => scores));
    }

    [Fact]
    public void TryAddMethodVariantsPreserveExistingDictionaryValues()
    {
        var bank = LoadBank();
        var scoreMethod = bank.Questions.Single(item => item.Id == "methods-medium-write-try-add-score");
        var priceMethod = bank.Questions.Single(item => item.Id == "methods-medium-write-try-add-price");

        Assert.Equal("methods-dictionary-try-add", scoreMethod.VariantFamily);
        Assert.Contains("scores.TryAdd", scoreMethod.ReferenceSolution);
        Assert.Equal(3, scoreMethod.ReferenceCases.Count);
        Assert.Equal("methods-dictionary-try-add", priceMethod.VariantFamily);
        Assert.Contains("prices.TryAdd", priceMethod.ReferenceSolution);
        Assert.Equal(3, priceMethod.ReferenceCases.Count);

        var scores = new Dictionary<string, int> { ["Mia"] = 7 };
        Assert.True(scores.TryAdd("Noah", 5));
        Assert.False(scores.TryAdd("Mia", 10));
        Assert.Equal(7, scores["Mia"]);

        var prices = new Dictionary<int, decimal>();
        Assert.True(prices.TryAdd(12, 0m));
        Assert.False(prices.TryAdd(12, 9m));
        Assert.Equal(0m, prices[12]);
    }

    [Fact]
    public void HardDictionaryGuardsRequirePresenceAndAQualifyingValue()
    {
        var bank = LoadBank();
        var positivePrice = bank.Questions.Single(item => item.Id == "methods-hard-fill-positive-price");
        var scoreThreshold = bank.Questions.Single(item => item.Id == "methods-hard-fix-score-threshold");

        Assert.Equal("dictionary-guarded-value", positivePrice.VariantFamily);
        Assert.Equal("&&", CorrectOptionText(positivePrice));
        Assert.Equal("dictionary-guarded-value", scoreThreshold.VariantFamily);
        Assert.Contains("&&", scoreThreshold.ReferenceSolution);

        var prices = new Dictionary<string, decimal> { ["A4"] = 1.25m, ["FREE"] = 0m };
        Assert.True(prices.TryGetValue("A4", out var paidPrice) && paidPrice > 0m);
        Assert.False(prices.TryGetValue("FREE", out var zeroPrice) && zeroPrice > 0m);
        Assert.False(prices.TryGetValue("MISSING", out var missingPrice) && missingPrice > 0m);

        static bool MeetsThreshold(IReadOnlyDictionary<int, int> scores, int playerId, int threshold) =>
            scores.TryGetValue(playerId, out var score) && score >= threshold;
        var scores = new Dictionary<int, int> { [10] = 3, [11] = 8 };
        Assert.False(MeetsThreshold(scores, 10, 5));
        Assert.True(MeetsThreshold(scores, 11, 5));
        Assert.False(MeetsThreshold(scores, 99, 5));
    }

    [Fact]
    public void HardMethodsSecondMaximumSkipsDuplicatesAndHandlesEdgeValues()
    {
        var bank = LoadBank();
        var write = bank.Questions.Single(item => item.Id == "methods-hard-write-second-distinct-maximum");
        var repair = bank.Questions.Single(item => item.Id == "methods-hard-fix-distinct-maximum-tie");
        var prediction = bank.Questions.Single(item => item.Id == "methods-hard-predict-second-distinct-demotion");
        var demotionBlank = bank.Questions.Single(item => item.Id == "methods-hard-fill-second-distinct-demotion");

        Assert.Equal("second-distinct-maximum", write.VariantFamily);
        Assert.Equal(write.VariantFamily, repair.VariantFamily);
        Assert.Equal("write-method", write.Type);
        Assert.Equal("fix-bug", repair.Type);
        Assert.Equal(write.VariantFamily, prediction.VariantFamily);
        Assert.Equal(write.VariantFamily, demotionBlank.VariantFamily);
        Assert.Equal("predict-output", prediction.Type);
        Assert.Equal("fill-blank", demotionBlank.Type);
        Assert.Equal("value < largest.Value && (second is null || value > second.Value)", CorrectOptionText(repair));
        Assert.Equal("25", CorrectOptionText(prediction));
        Assert.Equal("25", prediction.ReferenceSolution.Replace("The code prints ", "").TrimEnd('.'));
        Assert.Equal("largest", CorrectOptionText(demotionBlank));
        Assert.Contains("second = largest;", demotionBlank.ReferenceSolution);
        Assert.Equal(
            new[] { "8", "-7", "-2147483648", "null", "null" },
            write.ReferenceCases.Select(testCase => testCase.Expected).ToArray());
        Assert.Equal(5, bank.Questions
            .Where(question => question.TopicId == "methods" && question.Difficulty == "hard")
            .Select(question => question.VariantFamily)
            .Distinct()
            .Count());

        var examples = new[]
        {
            (Name: "duplicate maximum", Values: new[] { 8, 12, 12, 5 }),
            (Name: "negative values", Values: new[] { -9, -4, -7 }),
            (Name: "integer boundary values", Values: new[] { int.MinValue, int.MaxValue }),
            (Name: "one distinct value", Values: new[] { 3, 3, 3 }),
            (Name: "empty input", Values: Array.Empty<int>())
        };

        foreach (var example in examples)
        {
            var expected = write.ReferenceCases.Single(testCase => testCase.Name == example.Name).Expected;
            var actual = SecondLargestDistinct(example.Values)?.ToString(CultureInfo.InvariantCulture) ?? "null";
            Assert.Equal(expected, actual);
        }

        Assert.Equal<int?>(12, CountDuplicateMaximumAsSecond(new[] { 8, 12, 12, 5 }));
        Assert.Equal<int?>(8, SecondLargestDistinct(new[] { 8, 12, 12, 5 }));
        Assert.Equal<int?>(25, SecondLargestDistinct(new[] { 20, 14, 30, 30, 25 }));

        static int? SecondLargestDistinct(IEnumerable<int> values)
        {
            int? largest = null;
            int? second = null;
            foreach (var value in values)
            {
                if (largest is null || value > largest.Value)
                {
                    second = largest;
                    largest = value;
                }
                else if (value < largest.Value && (second is null || value > second.Value))
                {
                    second = value;
                }
            }
            return second;
        }

        static int? CountDuplicateMaximumAsSecond(IEnumerable<int> values)
        {
            int? largest = null;
            int? second = null;
            foreach (var value in values)
            {
                if (largest is null || value > largest.Value)
                {
                    second = largest;
                    largest = value;
                }
                else if (second is null || value > second.Value)
                {
                    second = value;
                }
            }
            return second;
        }
    }

    [Fact]
    public void HardLinqSecondarySortKeepsThePrimaryKey()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-hard-predict-secondary-order");
        var correction = bank.Questions.Single(item => item.Id == "linq-hard-fix-primary-sort");

        Assert.Equal("linq-secondary-ordering", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, correction.VariantFamily);
        Assert.Equal("Alpha:2, Alpha:1, Beta:3", CorrectOptionText(prediction));
        Assert.Equal("ThenByDescending(entry => entry.Score)", CorrectOptionText(correction));

        var entries = new[]
        {
            (Team: "Beta", Score: 3),
            (Team: "Alpha", Score: 1),
            (Team: "Alpha", Score: 2)
        };
        var correctOrder = entries.OrderBy(entry => entry.Team)
            .ThenByDescending(entry => entry.Score)
            .Select(entry => $"{entry.Team}:{entry.Score}")
            .ToArray();
        Assert.Equal(new[] { "Alpha:2", "Alpha:1", "Beta:3" }, correctOrder);

        var replacedPrimary = entries.OrderBy(entry => entry.Team)
            .OrderByDescending(entry => entry.Score)
            .Select(entry => $"{entry.Team}:{entry.Score}")
            .ToArray();
        Assert.Equal(new[] { "Beta:3", "Alpha:2", "Alpha:1" }, replacedPrimary);
    }

    [Fact]
    public void HardLinqGroupAggregatesHandleRepeatedAndEmptyGroups()
    {
        var bank = LoadBank();
        var countsQuestion = bank.Questions.Single(item => item.Id == "linq-hard-fill-group-count");
        var totalsQuestion = bank.Questions.Single(item => item.Id == "linq-hard-fill-group-points");

        Assert.Equal("linq-grouped-aggregates", countsQuestion.VariantFamily);
        Assert.Equal("Count", CorrectOptionText(countsQuestion));
        Assert.Equal("linq-grouped-aggregates", totalsQuestion.VariantFamily);
        Assert.Equal("Sum", CorrectOptionText(totalsQuestion));

        var requests = new[] { (Region: "north", Id: 1), (Region: "south", Id: 2), (Region: "north", Id: 3) };
        var counts = requests.GroupBy(request => request.Region)
            .ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(2, counts["north"]);
        Assert.Equal(1, counts["south"]);
        var emptyCounts = Array.Empty<(string Region, int Id)>()
            .GroupBy(request => request.Region)
            .ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(0, emptyCounts.Count);

        var submissions = new[] { (Team: "red", Points: 4), (Team: "blue", Points: 3), (Team: "red", Points: 7) };
        var totals = submissions.GroupBy(submission => submission.Team)
            .ToDictionary(group => group.Key, group => group.Sum(submission => submission.Points));
        Assert.Equal(11, totals["red"]);
        Assert.Equal(3, totals["blue"]);
        var emptyTotals = Array.Empty<(string Team, int Points)>()
            .GroupBy(submission => submission.Team)
            .ToDictionary(group => group.Key, group => group.Sum(submission => submission.Points));
        Assert.Equal(0, emptyTotals.Count);
    }

    [Fact]
    public void EasyInterfaceMethodVariantsUseTheSuppliedContract()
    {
        var bank = LoadBank();
        var readName = bank.Questions.Single(item => item.Id == "interfaces-easy-write-read-name");
        var formatName = bank.Questions.Single(item => item.Id == "interfaces-easy-write-format-name");

        Assert.Equal("interface-member-method", readName.VariantFamily);
        Assert.Contains("person.Name", readName.ReferenceSolution);
        Assert.Equal(3, readName.ReferenceCases.Count);
        Assert.Equal("interface-member-method", formatName.VariantFamily);
        Assert.Contains("formatter.Format(name)", formatName.ReferenceSolution);
        Assert.Equal(3, formatName.ReferenceCases.Count);

        static string ReadName(INameContract person) => person.Name;
        static string FormatName(IMessageFormatterContract formatter, string name) => formatter.Format(name);

        Assert.Equal("Mina", ReadName(new NamedPerson("Mina")));
        Assert.Equal("Ada", ReadName(new AliasPerson("Ada")));
        Assert.Equal(string.Empty, ReadName(new NamedPerson(string.Empty)));
        Assert.Equal("Hello, Ada!", FormatName(new FriendlyMessageFormatter(), "Ada"));
        Assert.Equal("[Mia]", FormatName(new BracketMessageFormatter(), "Mia"));
        Assert.Equal("Hello, !", FormatName(new FriendlyMessageFormatter(), string.Empty));
    }

    [Fact]
    public void EveryFocusedConceptHasAnUnseenSiblingAtTheSameDifficulty()
    {
        var bank = LoadBank();

        Assert.All(bank.Questions.GroupBy(question => new { question.TopicId, question.VariantFamily, question.Difficulty }), family =>
        {
            Assert.True(family.Count() >= 2, $"{family.Key.TopicId}/{family.Key.VariantFamily}/{family.Key.Difficulty} needs a same-level retry.");
        });
    }

    [Fact]
    public void LinqWarmupHasEnoughDistinctCardsForAFocusedRound()
    {
        var bank = LoadBank();
        var linqWarmup = bank.Questions
            .Where(question => question.TopicId == "linq" && question.Difficulty == "easy")
            .ToList();

        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(linqWarmup, [], 5, new Random(seed)))
            .ToList();

        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void LinqSteadyHasEnoughDistinctCardsForAFocusedRound()
    {
        var bank = LoadBank();
        var linqSteady = bank.Questions
            .Where(question => question.TopicId == "linq" && question.Difficulty == "medium")
            .ToList();

        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(linqSteady, [], 5, new Random(seed)))
            .ToList();

        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void LinqJoinCountsDuplicateKeyPairsAndDeduplicatesMatchedIds()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "linq-hard-predict-join-duplicate-keys");
        var repair = bank.Questions.Single(item => item.Id == "linq-hard-fix-join-unique-matches");

        Assert.Equal("hard", prediction.Difficulty);
        Assert.Equal("linq-join-duplicate-keys", prediction.VariantFamily);
        Assert.Equal("4 rows", CorrectOptionText(prediction));
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("Apply Distinct() to the projected join result before counting.", CorrectOptionText(repair));
        Assert.Contains(".Distinct().Count()", repair.ReferenceSolution);
        Assert.False(repair.Hints.Any(hint => hint.Contains("Distinct", StringComparison.OrdinalIgnoreCase)));

        var submittedIds = new[] { 7, 7, 9 };
        var catalog = new[] { (Id: 7, Label: "A"), (Id: 7, Label: "B") };
        var joinedLabels = submittedIds.Join(catalog, id => id, item => item.Id, (id, item) => item.Label).ToArray();
        Assert.Equal(4, joinedLabels.Length);
        var matchedIds = submittedIds.Join(catalog, id => id, item => item.Id, (id, item) => id).ToArray();
        Assert.Equal(1, matchedIds.Distinct().Count());
        Assert.Equal(2, submittedIds.Distinct().Join(catalog, id => id, item => item.Id, (id, item) => id).Count());
    }

    [Fact]
    public void LinqStretchHasEnoughConceptsAndStylesForAFocusedRound()
    {
        var bank = LoadBank();
        var linqStretch = bank.Questions
            .Where(question => question.TopicId == "linq" && question.Difficulty == "hard")
            .ToList();

        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(linqStretch, [], 5, new Random(seed)))
            .ToList();

        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(5, linqStretch.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void MethodsStretchHasEnoughConceptsAndStylesForAFocusedRound()
    {
        var bank = LoadBank();
        var methodsStretch = bank.Questions
            .Where(question => question.TopicId == "methods" && question.Difficulty == "hard")
            .ToList();

        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(methodsStretch, [], 5, new Random(seed)))
            .ToList();

        Assert.Equal(5, methodsStretch.Select(question => question.VariantFamily).Distinct().Count());
        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void InterfacesWarmupHasEnoughDistinctCardsForAFocusedRound()
    {
        var bank = LoadBank();
        var interfacesWarmup = bank.Questions
            .Where(question => question.TopicId == "interfaces" && question.Difficulty == "easy")
            .ToList();

        Assert.Equal(5, interfacesWarmup.Select(question => question.VariantFamily).Distinct().Count());

        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(interfacesWarmup, [], 5, new Random(seed)))
            .ToList();

        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.InRange(selected.Select(question => question.VariantFamily).Distinct().Count(), 4, 5);
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void InterfaceDispatchHintGuidesWithoutNamingTheMember()
    {
        var question = LoadBank().Questions.Single(item => item.Id == "interfaces-medium-fill-output");
        var hintText = string.Join(" ", question.Hints);

        Assert.Equal("Format", CorrectOptionText(question));
        Assert.True(hintText.Contains("interface contract", StringComparison.OrdinalIgnoreCase));
        Assert.False(hintText.Contains("Format", StringComparison.Ordinal));
    }

    [Fact]
    public void ExplicitImplementationsChooseTheMatchingInterfaceMember()
    {
        var bank = LoadBank();
        var dispatch = bank.Questions.Single(item => item.Id == "interfaces-medium-predict-explicit-implementations");
        var fix = bank.Questions.Single(item => item.Id == "interfaces-medium-fix-explicit-call");

        Assert.Equal("explicit-interface-implementation", dispatch.VariantFamily);
        Assert.Equal(dispatch.VariantFamily, fix.VariantFamily);
        Assert.Equal("short, then report", CorrectOptionText(dispatch));
        Assert.Equal("interface-reference", fix.CorrectOptionId);
        Assert.Contains("INameWriter nameWriter = writer", fix.ReferenceSolution);

        IShortNameContract shortName = new MultiExplicitFormat();
        IReportNameContract reportName = new MultiExplicitFormat();
        Assert.Equal("short", shortName.Format());
        Assert.Equal("report", reportName.Format());

        INameWriterContract nameWriter = new ExplicitNameWriter();
        Assert.Equal("Name: Ada", nameWriter.Write("Ada"));
    }

    [Fact]
    public void InterfacesSteadyHasEnoughDistinctCardsForAFocusedRound()
    {
        var bank = LoadBank();
        var interfacesSteady = bank.Questions
            .Where(question => question.TopicId == "interfaces" && question.Difficulty == "medium")
            .ToList();

        Assert.Equal(7, interfacesSteady.Select(question => question.VariantFamily).Distinct().Count());

        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(interfacesSteady, [], 5, new Random(seed)))
            .ToList();

        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.InRange(selected.Select(question => question.VariantFamily).Distinct().Count(), 4, 5);
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void MethodsWarmupCanFillFiveCardsWithDistinctFamiliesAndAllStyles()
    {
        var bank = LoadBank();
        var methodsWarmup = bank.Questions
            .Where(question => question.TopicId == "methods" && question.Difficulty == "easy")
            .ToList();

        Assert.Equal(6, methodsWarmup.Select(question => question.VariantFamily).Distinct().Count());
        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(methodsWarmup, [], 5, new Random(seed)))
            .ToList();

        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void MethodsEasyStackUsesLastInFirstOutAndPopRemovesTheTop()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "methods-easy-predict-stack-lifo");
        var repair = bank.Questions.Single(item => item.Id == "methods-easy-fix-stack-pop");

        Assert.Equal("stack-lifo", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("Review, List, 2", CorrectOptionText(prediction));
        Assert.Equal("Use tasks.Pop().", CorrectOptionText(repair));

        var pages = new Stack<string>();
        pages.Push("Home");
        pages.Push("List");
        pages.Push("Review");
        Assert.Equal("Review", pages.Pop());
        Assert.Equal("List", pages.Peek());
        Assert.Equal(2, pages.Count);
        Assert.Equal(new[] { "List", "Home" }, pages.ToArray());

        Assert.Throws<InvalidOperationException>(() => new Stack<int>().Pop());
    }

    [Fact]
    public void MethodsEasyQueueUsesFifoEnqueueDequeueAndPeekBehavior()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "methods-easy-predict-queue-fifo");
        var repair = bank.Questions.Single(item => item.Id == "methods-easy-fix-queue-dequeue");

        Assert.Equal("queue-fifo", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("Ada, Mira, 2", CorrectOptionText(prediction));
        Assert.Equal("tasks.Dequeue()", CorrectOptionText(repair));

        var tasks = new Queue<string>(new[] { "Ada", "Mira" });
        tasks.Enqueue("Lin");
        Assert.Equal("Ada", tasks.Dequeue());
        Assert.Equal("Mira", tasks.Peek());
        Assert.Equal(2, tasks.Count);
        Assert.Equal(new[] { "Mira", "Lin" }, tasks.ToArray());

        Assert.Throws<InvalidOperationException>(() => new Queue<int>().Dequeue());
    }

    [Fact]
    public void MethodsEasyTryDequeueDistinguishesAStoredZeroFromAnEmptyQueue()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(item => item.Id == "methods-easy-fill-queue-try-dequeue");
        var prediction = bank.Questions.Single(item => item.Id == "methods-easy-predict-queue-try-dequeue-zero");

        Assert.Equal("easy", fill.Difficulty);
        Assert.Equal("fill-blank", fill.Type);
        Assert.Equal("queue-fifo", fill.VariantFamily);
        Assert.Equal("TryDequeue", CorrectOptionText(fill));
        Assert.Contains("tasks.TryDequeue(out var nextTask)", fill.ReferenceSolution);
        Assert.False(fill.Hints.Any(hint => hint.Contains("TryDequeue", StringComparison.OrdinalIgnoreCase)));

        Assert.Equal(fill.VariantFamily, prediction.VariantFamily);
        Assert.Equal("predict-output", prediction.Type);
        Assert.Equal("True: 0 | False: 0", CorrectOptionText(prediction));

        var tasks = new Queue<int>(new[] { 0 });
        Assert.True(tasks.TryDequeue(out var storedZero));
        Assert.Equal(0, storedZero);
        Assert.Empty(tasks);
        Assert.False(tasks.TryDequeue(out var missingValue));
        Assert.Equal(0, missingValue);
    }

    [Fact]
    public void MethodsEasyCounterStartsAtZeroAndMatchesItsReferenceCases()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "methods-easy-fix-counter-initialization");

        Assert.Equal("count-matching-values", question.VariantFamily);
        Assert.Equal("a", question.CorrectOptionId);
        Assert.Equal("Initialize count to 0 before the loop.", CorrectOptionText(question));

        static int CountPositive(IReadOnlyList<int> values)
        {
            var count = 0;
            foreach (var value in values)
                if (value > 0) count++;
            return count;
        }

        Assert.Equal("2", question.ReferenceCases[0].Expected);
        Assert.Equal(2, CountPositive([4, -1, 7]));
        Assert.Equal("0", question.ReferenceCases[1].Expected);
        Assert.Equal(0, CountPositive([]));
        Assert.Equal("0", question.ReferenceCases[2].Expected);
        Assert.Equal(0, CountPositive([-2, 0]));
    }

    [Fact]
    public void MethodsSteadyCanFillFiveCardsWithDistinctFamiliesAndAllStyles()
    {
        var bank = LoadBank();
        var methodsSteady = bank.Questions
            .Where(question => question.TopicId == "methods" && question.Difficulty == "medium")
            .ToList();

        Assert.Equal(5, methodsSteady.Select(question => question.VariantFamily).Distinct().Count());
        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(methodsSteady, [], 5, new Random(seed)))
            .ToList();

        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Fact]
    public void MethodsMediumRemoveAllRemovesEveryPredicateMatchAndReturnsTheCount()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "methods-medium-predict-remove-all-matches");
        var repair = bank.Questions.Single(item => item.Id == "methods-medium-fix-remove-only-first-match");

        Assert.Equal("list-remove-all-matches", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("2: 7, 7, 9", CorrectOptionText(prediction));
        Assert.Equal("Use tags.RemoveAll(tag => tag == \"new\").", CorrectOptionText(repair));

        var levels = new List<int> { 2, 7, 4, 7, 9 };
        Assert.Equal(2, levels.RemoveAll(level => level < 5));
        Assert.Equal(new[] { 7, 7, 9 }, levels);

        var tags = new List<string> { "new", "sale", "new" };
        Assert.Equal(2, tags.RemoveAll(tag => tag == "new"));
        Assert.Equal(new[] { "sale" }, tags);

        var unchanged = new List<int> { 4, 6 };
        Assert.Equal(0, unchanged.RemoveAll(value => value < 0));
        Assert.Equal(new[] { 4, 6 }, unchanged);
        Assert.Equal(0, new List<int>().RemoveAll(value => value < 0));
    }

    [Fact]
    public void FoundationsWarmupHasEnoughDistinctCardsForAFocusedRound()
    {
        var bank = LoadBank();
        var foundationsWarmup = bank.Questions
            .Where(question => question.TopicId == "foundations" && question.Difficulty == "easy")
            .ToList();

        var selected = SessionPlanner.Select(foundationsWarmup, [], 5, new Random(12));

        Assert.Equal(5, selected.Count);
        Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
        Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
    }

    [Fact]
    public void FoundationsEasyLastColorHandlesEmptySingleAndMultipleItems()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "foundations-easy-write-last-color");

        Assert.Equal("zero-based-index", question.VariantFamily);
        Assert.Equal(3, question.ReferenceCases.Count);

        static string? LastColor(IReadOnlyList<string> colors)
        {
            if (colors.Count == 0) return null;
            return colors[colors.Count - 1];
        }

        Assert.Equal("null", question.ReferenceCases[0].Expected);
        Assert.Null(LastColor([]));
        Assert.Equal("red", question.ReferenceCases[1].Expected);
        Assert.Equal("red", LastColor(["red"]));
        Assert.Equal("mint", question.ReferenceCases[2].Expected);
        Assert.Equal("mint", LastColor(["blue", "gold", "mint"]));
    }

    [Fact]
    public void FoundationsSteadyHasEnoughDistinctCardsForAFocusedRound()
    {
        var bank = LoadBank();
        var foundationsSteady = bank.Questions
            .Where(question => question.TopicId == "foundations" && question.Difficulty == "medium")
            .ToList();

        var selected = SessionPlanner.Select(foundationsSteady, [], 5, new Random(12));

        Assert.Equal(5, selected.Count);
        Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
        Assert.InRange(selected.Select(question => question.VariantFamily).Distinct().Count(), 4, 5);
    }

    [Fact]
    public void FoundationsMediumPairsNullConditionalAccessAndPrediction()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(question => question.Id == "foundations-medium-fill-null-conditional");
        var prediction = bank.Questions.Single(question => question.Id == "foundations-medium-predict-null-chain");

        Assert.Equal("foundations-null-conditional", fill.VariantFamily);
        Assert.Equal("?.", CorrectOptionText(fill));
        Assert.Equal(fill.VariantFamily, prediction.VariantFamily);
        Assert.Equal("Guest", CorrectOptionText(prediction));
    }

    [Fact]
    public void FoundationsMediumCaseInsensitiveEqualityUsesOrdinalComparison()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(question => question.Id == "foundations-medium-predict-case-insensitive-equality");
        var fix = bank.Questions.Single(question => question.Id == "foundations-medium-fix-case-insensitive-equality");

        Assert.Equal("foundations-string-equality", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, fix.VariantFamily);
        Assert.Equal("True", CorrectOptionText(prediction));
        Assert.Contains("StringComparison.OrdinalIgnoreCase", CorrectOptionText(fix));

        Assert.True(string.Equals("READY", "ready", StringComparison.OrdinalIgnoreCase));
        Assert.False(string.Equals("QUIT!", "quit", StringComparison.OrdinalIgnoreCase));
        Assert.False(string.Equals("READY", "ready", StringComparison.Ordinal));
    }

    [Fact]
    public void HardFoundationsAdditionWidensBeforeTheOperation()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(question => question.Id == "foundations-hard-fill-widen-before-add");
        var fix = bank.Questions.Single(question => question.Id == "foundations-hard-fix-widen-before-add");
        Assert.Equal("widen-before-addition", fill.VariantFamily);
        Assert.Equal("widen-before-addition", fix.VariantFamily);
        Assert.Equal("long", CorrectOptionText(fill));
        Assert.Contains("(long)left + right", fix.ReferenceSolution);

        static long Add(int left, int right) => (long)left + right;
        Assert.Equal(2147483648L, Add(int.MaxValue, 1));
        Assert.Equal(-2147483649L, Add(int.MinValue, -1));
        Assert.Equal(0L, Add(-12, 12));
    }

    [Fact]
    public void HardFoundationsCheckedAdditionReportsOverflowBeforeReturning()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "foundations-hard-predict-checked-overflow");
        var fix = bank.Questions.Single(item => item.Id == "foundations-hard-fix-checked-increment");

        Assert.Equal("checked-integer-overflow", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, fix.VariantFamily);
        Assert.Equal("It throws OverflowException before a value is printed.", CorrectOptionText(prediction));
        Assert.Equal("Use checked(value + 1).", CorrectOptionText(fix));

        static int Increment(int value) => checked(value + 1);

        Assert.Equal(7, Increment(6));
        Assert.Equal(int.MaxValue, Increment(int.MaxValue - 1));
        Assert.Throws<OverflowException>(() =>
        {
            _ = Increment(int.MaxValue);
        });

        var output = new StringWriter();
        Assert.Throws<OverflowException>(() =>
        {
            output.WriteLine(Increment(int.MaxValue));
        });
        Assert.Empty(output.ToString());
    }

    [Fact]
    public void HardFoundationsRecordEqualityDistinguishesValuesFromReferencesAndSupportsSetLookup()
    {
        var bank = LoadBank();
        var prediction = bank.Questions.Single(item => item.Id == "foundations-hard-predict-record-value-equality");
        var repair = bank.Questions.Single(item => item.Id == "foundations-hard-fix-record-membership-equality");

        Assert.Equal("record-value-equality", prediction.VariantFamily);
        Assert.Equal(prediction.VariantFamily, repair.VariantFamily);
        Assert.Equal("True, then False.", CorrectOptionText(prediction));
        Assert.Equal("Use badges.Contains(candidate), which applies the record's value equality.", CorrectOptionText(repair));
        Assert.Equal(6, bank.Questions
            .Where(question => question.TopicId == "foundations" && question.Difficulty == "hard")
            .Select(question => question.VariantFamily)
            .Distinct()
            .Count());

        var saved = new ReferenceBadge("LINQ");
        var candidate = new ReferenceBadge("LINQ");
        var different = new ReferenceBadge("Methods");
        Assert.False(object.ReferenceEquals(saved, candidate));
        Assert.True(saved == candidate);
        Assert.False(saved == different);

        var badges = new HashSet<ReferenceBadge> { saved };
        Assert.True(badges.Contains(candidate));
        Assert.False(badges.Any(badge => object.ReferenceEquals(badge, candidate)));

        var stretch = bank.Questions
            .Where(question => question.TopicId == "foundations" && question.Difficulty == "hard")
            .ToList();
        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(stretch, [], 5, new Random(seed)))
            .ToList();
        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
    }

    [Theory]
    [InlineData("linq", "easy")]
    [InlineData("linq", "medium")]
    [InlineData("methods", "easy")]
    [InlineData("methods", "medium")]
    [InlineData("interfaces", "easy")]
    [InlineData("interfaces", "medium")]
    [InlineData("foundations", "easy")]
    [InlineData("foundations", "medium")]
    public void EveryWarmupAndSteadyPoolOffersAllStylesInFiveQuestionRounds(string topicId, string difficulty)
    {
        var bank = LoadBank();
        var pool = bank.Questions
            .Where(question => question.TopicId == topicId && question.Difficulty == difficulty)
            .ToList();

        Assert.True(pool.Count >= 5);
        for (var seed = 0; seed < 16; seed++)
        {
            var selected = SessionPlanner.Select(pool, [], 5, new Random(seed));
            Assert.Equal(5, selected.Count);
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        }
    }

    [Theory]
    [InlineData("linq")]
    [InlineData("methods")]
    [InlineData("interfaces")]
    [InlineData("foundations")]
    public void EveryStretchPoolVariesFiveCardRoundsAcrossFamiliesAndStyles(string topicId)
    {
        var bank = LoadBank();
        var stretch = bank.Questions
            .Where(question => question.TopicId == topicId && question.Difficulty == "hard")
            .ToList();

        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(stretch, [], 5, new Random(seed)))
            .ToList();

        Assert.True(stretch.Count >= 7, $"{topicId} needs at least seven cards for varied stretch rounds.");
        var expectedFamilyCount = stretch.Select(question => question.VariantFamily).Distinct().Count();
        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(Math.Min(5, expectedFamilyCount), selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
        Assert.True(selections.SelectMany(selected => selected).Select(question => question.Id).Distinct().Count() > 5);
    }

    [Fact]
    public void MediumInterfaceDiscountRuleFloorsItsResultAtZero()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "interfaces-medium-write-floor-discount");

        Assert.Equal("interface-rule-contract", question.VariantFamily);
        Assert.Contains("Math.Max(0m", question.ReferenceSolution);

        static decimal ApplyDiscount(decimal price, decimal discount) => Math.Max(0m, price - discount);

        Assert.Equal("85", question.ReferenceCases[0].Expected);
        Assert.Equal(85m, ApplyDiscount(100m, 15m));
        Assert.Equal("0", question.ReferenceCases[1].Expected);
        Assert.Equal(0m, ApplyDiscount(30m, 50m));
        Assert.Equal("0", question.ReferenceCases[2].Expected);
        Assert.Equal(0m, ApplyDiscount(20m, 20m));
    }

    [Fact]
    public void InterfacesStretchHasComparableConstraintsAndVariedFiveCardRounds()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(question => question.Id == "interfaces-hard-fill-generic-comparison");
        var fix = bank.Questions.Single(question => question.Id == "interfaces-hard-fix-generic-comparison-constraint");
        Assert.Equal("generic-comparable-constraint", fill.VariantFamily);
        Assert.Equal("generic-comparable-constraint", fix.VariantFamily);
        Assert.Equal("second", CorrectOptionText(fill));
        Assert.Contains("IComparable<T>", CorrectOptionText(fix));

        static T Larger<T>(T first, T second) where T : IComparable<T> =>
            first.CompareTo(second) >= 0 ? first : second;

        Assert.Equal(9, Larger(9, 4));
        Assert.Equal(9, Larger(4, 9));
        Assert.Equal(5, Larger(5, 5));
        Assert.Equal(-2, Larger(-2, -7));

        var stretch = bank.Questions
            .Where(question => question.TopicId == "interfaces" && question.Difficulty == "hard")
            .ToList();
        Assert.Equal(6, stretch.Select(question => question.VariantFamily).Distinct().Count());
        var selections = Enumerable.Range(0, 32)
            .Select(seed => SessionPlanner.Select(stretch, [], 5, new Random(seed)))
            .ToList();
        Assert.All(selections, selected =>
        {
            Assert.Equal(5, selected.Count);
            Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
            Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
            Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        });
        Assert.True(selections.SelectMany(selected => selected).Select(question => question.Id).Distinct().Count() > 5);
    }

    [Fact]
    public void InterfacesHardEnumerableVarianceWidensAndOfTypeFiltersNarrowValues()
    {
        var bank = LoadBank();
        var covariance = bank.Questions.Single(item => item.Id == "interfaces-hard-predict-enumerable-covariance");
        var narrowing = bank.Questions.Single(item => item.Id == "interfaces-hard-fix-enumerable-narrowing");

        Assert.Equal("enumerable-covariance", covariance.VariantFamily);
        Assert.Equal(covariance.VariantFamily, narrowing.VariantFamily);
        Assert.Equal("The assignment compiles and prints Ada, Mira.", CorrectOptionText(covariance));
        Assert.Equal("IEnumerable<string> names = values.OfType<string>();", CorrectOptionText(narrowing));
        Assert.Contains("covariant", covariance.Explanation);
        Assert.Contains("OfType<string>()", narrowing.Explanation);
        Assert.Equal(6, bank.Questions
            .Where(question => question.TopicId == "interfaces" && question.Difficulty == "hard")
            .Select(question => question.VariantFamily)
            .Distinct()
            .Count());

        IEnumerable<string> names = new List<string> { "Ada", "Mira" };
        IEnumerable<object> items = names;
        Assert.Equal("Ada, Mira", string.Join(", ", items));

        IEnumerable<object> mixed = new object[] { "Ada", 5, "Mira" };
        Assert.Equal(new[] { "Ada", "Mira" }, mixed.OfType<string>().ToArray());
        Assert.Throws<InvalidCastException>(() => mixed.Cast<string>().ToArray());
        Assert.Empty(Array.Empty<object>().OfType<string>());
    }

    [Fact]
    public void InterfacesHardComparerUsesOrderingContractsForMixedCaseNegativeTiesAndEmptyInputs()
    {
        var bank = LoadBank();
        var fill = bank.Questions.Single(item => item.Id == "interfaces-hard-fill-ordinal-comparer");
        var predict = bank.Questions.Single(item => item.Id == "interfaces-hard-predict-custom-comparer-order");

        Assert.Equal("interface-comparer-contract", fill.VariantFamily);
        Assert.Equal(fill.VariantFamily, predict.VariantFamily);
        Assert.Equal("fill-blank", fill.Type);
        Assert.Equal("predict-output", predict.Type);
        Assert.Equal("StringComparer.OrdinalIgnoreCase", CorrectOptionText(fill));
        Assert.Equal("It places larger scores first and prints 7, 4, -2.", CorrectOptionText(predict));
        Assert.Contains("IComparer<string>", fill.Explanation);
        Assert.Contains("IComparer<int>", predict.Code);
        Assert.Equal(6, bank.Questions
            .Where(question => question.TopicId == "interfaces" && question.Difficulty == "hard")
            .Select(question => question.VariantFamily)
            .Distinct()
            .Count());

        var names = new[] { "pear", "Apple", "apricot" };
        Array.Sort(names, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(new[] { "Apple", "apricot", "pear" }, names);
        Assert.Equal(0, StringComparer.OrdinalIgnoreCase.Compare("Ada", "ada"));
        var emptyNames = Array.Empty<string>();
        Array.Sort(emptyNames, StringComparer.OrdinalIgnoreCase);
        Assert.Empty(emptyNames);

        IComparer<int> descending = Comparer<int>.Create((left, right) => right.CompareTo(left));
        var scores = new[] { -3, 2, -3, 0 };
        Array.Sort(scores, descending);
        Assert.Equal(new[] { 2, 0, -3, -3 }, scores);
        Assert.Equal(0, descending.Compare(5, 5));
        var emptyScores = Array.Empty<int>();
        Array.Sort(emptyScores, descending);
        Assert.Empty(emptyScores);
    }

    [Fact]
    public void InterfacesHardInheritedContractReferenceImplementsBothMembers()
    {
        var bank = LoadBank();
        var write = bank.Questions.Single(item => item.Id == "interfaces-hard-write-derived-contract-members");
        var fix = bank.Questions.Single(item => item.Id == "interfaces-hard-fix-inherited-contract-member");

        Assert.Equal("interface-inherited-contract", write.VariantFamily);
        Assert.Equal(write.VariantFamily, fix.VariantFamily);
        Assert.Equal("write-method", write.Type);
        Assert.Equal("fix-bug", fix.Type);
        Assert.Equal("public string Read() => message;", CorrectOptionText(fix));

        IResettableTextSourceContract source = new MemoryTextSourceContract();
        Assert.Equal("ready", write.ReferenceCases[0].Expected);
        Assert.Equal(write.ReferenceCases[0].Expected, source.Read());
        source.Reset();
        Assert.Equal("\"\"", write.ReferenceCases[1].Expected);
        Assert.Equal(string.Empty, source.Read());
    }

    [Fact]
    public void BankValidatorRejectsDuplicatePromptsAcrossTopics()
    {
        var bank = LoadBank();
        var duplicate = bank.Questions[1];
        duplicate.Prompt = bank.Questions[0].Prompt.ToUpperInvariant();
        duplicate.TopicId = bank.Questions[0].TopicId == "methods" ? "linq" : "methods";

        var errors = QuestionBankValidator.Validate(bank);

        Assert.Contains(errors, error => error.Contains("duplicate prompt across the bank", StringComparison.Ordinal));
    }

    [Fact]
    public void BankValidatorRejectsFillBlankQuestionsWithoutAVisibleCodeMarker()
    {
        var bank = LoadBank();
        var question = bank.Questions.First(item => item.Type == "fill-blank");
        question.Code = question.Code?.Replace("_", "", StringComparison.Ordinal);

        var errors = QuestionBankValidator.Validate(bank);

        Assert.Contains(errors, error => error.Contains("visible blank marker in code", StringComparison.Ordinal));
    }

    [Fact]
    public void BankValidatorRejectsAConceptWithoutARetrySibling()
    {
        var bank = LoadBank();
        bank.Questions[0].VariantFamily = "unpaired-concept";

        var errors = QuestionBankValidator.Validate(bank);

        Assert.Contains(errors, error => error.Contains("unpaired-concept", StringComparison.Ordinal));
    }

    [Fact]
    public void BankValidatorRejectsASiblingOnlyAtAnotherDifficulty()
    {
        var bank = LoadBank();
        bank.Questions.Single(question => question.Id == "foundations-easy-predict-integer-average").Difficulty = "hard";

        var errors = QuestionBankValidator.Validate(bank);

        Assert.Contains(errors, error => error.Contains("same difficulty", StringComparison.Ordinal));
    }

    [Fact]
    public void BankValidatorRejectsDuplicateCodeAndAnswerContentWithDifferentWording()
    {
        var bank = LoadBank();
        var original = bank.Questions[0];
        var duplicate = bank.Questions[1];
        duplicate.Id = "same-content-different-id";
        duplicate.TopicId = original.TopicId;
        duplicate.Difficulty = original.Difficulty;
        duplicate.Type = original.Type;
        duplicate.VariantFamily = original.VariantFamily;
        duplicate.Code = original.Code;
        duplicate.Prompt = original.Prompt + " Use the same snippet and choose again.";
        duplicate.Options = original.Options.Select(option => new QuestionOption { Id = option.Id, Text = option.Text }).ToList();
        duplicate.CorrectOptionId = original.CorrectOptionId;

        var errors = QuestionBankValidator.Validate(bank);

        Assert.Contains(errors, error => error.Contains("duplicate practice content", StringComparison.Ordinal));
    }

    [Fact]
    public void BankValidatorRejectsDuplicateFillContentWhenBlankWidthDiffers()
    {
        var bank = LoadBank();
        var original = bank.Questions.Single(item => item.Id == "methods-easy-fill-try-get-price");
        var duplicate = new PracticeQuestion
        {
            Id = "methods-medium-duplicate-lookup-width",
            TopicId = original.TopicId,
            Difficulty = "medium",
            Type = original.Type,
            VariantFamily = original.VariantFamily,
            Tags = original.Tags.ToList(),
            Title = "Repeated dictionary lookup",
            Prompt = original.Prompt + " Use a differently worded prompt.",
            Code = original.Code!.Replace("___", "_____"),
            Options = original.Options.Select(option => new QuestionOption { Id = option.Id, Text = option.Text }).ToList(),
            CorrectOptionId = original.CorrectOptionId,
            Hints = original.Hints.ToList(),
            Explanation = original.Explanation,
            ReferenceSolution = original.ReferenceSolution
        };
        bank.Questions.Add(duplicate);

        var errors = QuestionBankValidator.Validate(bank);

        Assert.Contains(errors, error => error.Contains("duplicate practice content", StringComparison.Ordinal));
    }

    [Fact]
    public void PlannerUsesLeastRecentlySeenCardsWhenNoFreshQuestionRemains()
    {
        var bank = LoadBank();
        var pool = bank.Questions
            .Where(question => question.TopicId == "linq" && question.Difficulty == "easy" &&
                question.VariantFamily == "linq-where-select" && question.Type == "predict-output")
            .Take(4)
            .ToList();
        var recentlySeenNewestFirst = pool.Select(question => question.Id).ToArray();

        var selected = SessionPlanner.Select(pool, recentlySeenNewestFirst, 5, new Random(21));

        Assert.Equal(pool.Count, selected.Count);
        Assert.Equal(pool[^1].Id, selected[0].Id);
        Assert.Equal(pool.Count, selected.Select(question => question.Id).Distinct().Count());
    }

    [Fact]
    public void PlannerPreservesConceptVarietyWhenEveryHardQuestionWasSeen()
    {
        var bank = LoadBank();
        var pool = bank.Questions
            .Where(question => question.TopicId == "linq" && question.Difficulty == "hard")
            .ToList();
        var recentlySeenNewestFirst = pool.Select(question => question.Id).ToArray();

        var selected = SessionPlanner.Select(pool, recentlySeenNewestFirst, 5, new Random(21));

        Assert.Equal(5, selected.Count);
        Assert.Equal(5, selected.Select(question => question.Id).Distinct().Count());
        Assert.Equal(5, selected.Select(question => question.VariantFamily).Distinct().Count());
        Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
    }

    [Fact]
    public void PlannerUsesRecentCardsWhenTheyPreserveQuestionStyleVariety()
    {
        var pool = LoadBank().Questions
            .Where(question => question.TopicId == "linq" && question.Difficulty == "easy")
            .ToList();
        var recentIds = pool
            .Where(question => question.Type != "predict-output")
            .Select(question => question.Id)
            .ToArray();

        var selected = SessionPlanner.Select(pool, recentIds, 5, new Random(9));

        Assert.Equal(5, selected.Count);
        Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
        Assert.Contains(selected, question => recentIds.Contains(question.Id));
    }

    [Fact]
    public void PlannerAvoidsRecentQuestionsAndVariesQuestionTypes()
    {
        var bank = LoadBank();
        var recent = bank.Questions.Take(4).Select(question => question.Id).ToArray();
        var selected = SessionPlanner.Select(bank.Questions, recent, 5, new Random(9));
        Assert.Equal(5, selected.Count);
        Assert.DoesNotContain(selected, question => recent.Contains(question.Id));
        Assert.Equal(4, selected.Select(question => question.Type).Distinct().Count());
    }

    [Fact]
    public void PlannerSpreadsQuickPlayAcrossTopicsWhenEveryTopicHasFreshStyles()
    {
        var bank = LoadBank();

        for (var seed = 0; seed < 25; seed++)
        {
            var selected = SessionPlanner.Select(bank.Questions, [], 5, new Random(seed));
            Assert.Equal(4, selected.Take(4).Select(question => question.Type).Distinct().Count());
            Assert.Equal(4, selected.Take(4).Select(question => question.TopicId).Distinct().Count());
            Assert.Equal(5, selected.Select(question => (question.TopicId, question.VariantFamily)).Distinct().Count());
        }
    }

    [Fact]
    public void PlannerRepeatsAConceptOnlyWhenTheFilteredPoolHasNoAlternative()
    {
        var bank = LoadBank();
        var sameConceptPool = bank.Questions.Where(question =>
            question.TopicId == "foundations" && question.Difficulty == "easy" && question.VariantFamily == "safe-average").ToList();

        var selected = SessionPlanner.Select(sameConceptPool, [], 5, new Random(4));

        Assert.Equal(sameConceptPool.Count, selected.Count);
        Assert.All(selected, question => Assert.Equal("safe-average", question.VariantFamily));
    }

    [Fact]
    public void PlannerUsesTheAvailablePoolWhenItIsSmallerThanFive()
    {
        var bank = LoadBank();
        var narrowPool = bank.Questions.Where(question => question.TopicId == "foundations" && question.Difficulty == "hard").Take(4);
        var selected = SessionPlanner.Select(narrowPool, [], 5, new Random(4));
        Assert.Equal(4, selected.Count);
    }

    [Fact]
    public void MethodsMediumMaximumMethodHandlesEmptyAndNegativeSequences()
    {
        var bank = LoadBank();
        var method = bank.Questions.Single(item => item.Id == "methods-medium-write-maximum-or-null");
        var fix = bank.Questions.Single(item => item.Id == "methods-medium-fix-maximum-negative-values");

        Assert.Equal("write-method", method.Type);
        Assert.Equal("loop-maximum", method.VariantFamily);
        Assert.Equal(method.VariantFamily, fix.VariantFamily);
        Assert.Equal(new[] { "11", "-3", "null", "9", "8" },
            method.ReferenceCases.Select(testCase => testCase.Expected).ToArray());

        Assert.Equal<int?>(11, LargestOrNull([4, -2, 11, 7]));
        Assert.Equal<int?>(-3, LargestOrNull([-7, -3, -5]));
        Assert.Null(LargestOrNull([]));
        Assert.Equal<int?>(9, LargestOrNull([9]));
        Assert.Equal<int?>(8, LargestOrNull([4, 8, 8]));

        static int? LargestOrNull(IEnumerable<int> values)
        {
            int? largest = null;
            foreach (var value in values)
                if (largest is null || value > largest.Value) largest = value;
            return largest;
        }
    }

    [Fact]
    public void ObjectiveVariantReferenceAnswersMatchCSharpBehavior()
    {
        var bank = LoadBank();

        var tiedTop = Question(bank, "linq-medium-predict-top-score-tie");
        Assert.Equal("9", CorrectOptionText(tiedTop));
        Assert.Equal(9, new[] { 5, 9, 9, 3 }.OrderByDescending(score => score).FirstOrDefault());

        var negativeMaximum = Question(bank, "methods-medium-fix-maximum-negative-values");
        Assert.Contains("scores[0]", CorrectOptionText(negativeMaximum));
        Assert.Equal(-3, LargestNonEmpty([-7, -3, -5]));

        var missingOutValue = Question(bank, "methods-hard-predict-out-not-found");
        Assert.Equal("false, then -1", CorrectOptionText(missingOutValue));
        Assert.False(TryFind([4, 7, 4], 9, out var index));
        Assert.Equal(-1, index);

        var explicitContract = Question(bank, "interfaces-hard-predict-explicit-contract");
        Assert.Equal("gold", CorrectOptionText(explicitContract));
        IExplicitKey key = new ExplicitKey();
        Assert.Equal("gold", key.Read());

        var plural = Question(bank, "foundations-easy-predict-interpolated-plural");
        Assert.Equal("3 items", CorrectOptionText(plural));
        var count = 3;
        Assert.Equal("3 items", $"{count} item{(count == 1 ? "" : "s")}");

        var integerAverage = Question(bank, "foundations-easy-predict-integer-average");
        Assert.Equal("1", CorrectOptionText(integerAverage));
        Assert.Equal(1, new[] { 1, 2 }.Sum() / new[] { 1, 2 }.Length);

        var lastIndex = Question(bank, "foundations-easy-fix-index-last-item");
        Assert.Contains("Length - 1", CorrectOptionText(lastIndex));
        var colors = new[] { "blue", "gold", "mint" };
        Assert.Equal("mint", colors[colors.Length - 1]);

        var successfulParse = Question(bank, "foundations-hard-predict-short-circuit-success");
        Assert.Equal("true, then 12", CorrectOptionText(successfulParse));
        var valid = int.TryParse("12", out var number) && number > 0;
        Assert.True(valid);
        Assert.Equal(12, number);

        var filterThenTake = Question(bank, "linq-medium-predict-filter-then-take");
        Assert.Equal("50, 80", CorrectOptionText(filterThenTake));
        var shapedScores = new[] { 2, 5, 8, 11 }
            .Where(value => value > 4)
            .Take(2)
            .Select(value => value * 10);
        Assert.Equal("50, 80", string.Join(", ", shapedScores));

        var filterSelectBoundary = Question(bank, "linq-medium-predict-where-select-boundary");
        Assert.Equal("12, 18, 24", CorrectOptionText(filterSelectBoundary));
        var filteredDoubledScores = new[] { 4, 6, 9, 12 }
            .Where(scoreValue => scoreValue >= 6)
            .Select(scoreValue => scoreValue * 2);
        Assert.Equal("12, 18, 24", string.Join(", ", filteredDoubledScores));

        var takeAfterFilter = Question(bank, "linq-medium-fill-take-after-filter");
        Assert.Equal("2", CorrectOptionText(takeAfterFilter));
        var limitedScores = new[] { 1, 3, 7, 10, 12 }
            .Where(scoreValue => scoreValue >= 6)
            .Take(int.Parse(CorrectOptionText(takeAfterFilter), CultureInfo.InvariantCulture))
            .Select(scoreValue => scoreValue + 1);
        Assert.Equal("8, 11", string.Join(", ", limitedScores));

        var caseSensitiveContains = Question(bank, "methods-easy-predict-contains-case");
        Assert.Equal("False", CorrectOptionText(caseSensitiveContains));
        Assert.False(new List<string> { "Maple", "Oak" }.Contains("maple"));

        var firstLabelFix = Question(bank, "methods-easy-fix-first-label-last-match");
        Assert.Contains("Return label inside", CorrectOptionText(firstLabelFix));
        Assert.Equal("Oak", FirstLabel([null, "Oak", "Pine"]));

        var stepDispatch = Question(bank, "interfaces-easy-predict-dispatch-step");
        Assert.Equal("8", CorrectOptionText(stepDispatch));
        IStep step = new DoubleStep();
        Assert.Equal(8, step.Move(4));

        var statusProperty = Question(bank, "interfaces-easy-fill-interface-property");
        Assert.Equal("status.Label", CorrectOptionText(statusProperty));
        IStatus status = new ReadyStatus();
        Assert.Equal("Ready", status.Label);

        var publicImplementation = Question(bank, "interfaces-easy-fix-public-implementation");
        Assert.Contains("Add public", CorrectOptionText(publicImplementation));
        IResettable counter = new ResettableCounter();
        counter.Reset();
        Assert.Equal(0, ((ResettableCounter)counter).Value);

        var bothContracts = Question(bank, "interfaces-easy-fill-multiple-contracts");
        Assert.Equal("IName, IScore", CorrectOptionText(bothContracts));
        var bothContractsFix = Question(bank, "interfaces-easy-fix-multiple-contracts");
        Assert.Contains(", IScore", CorrectOptionText(bothContractsFix));
        var multiContractPlayer = new MultiContractPlayer();
        IMultiName throughName = multiContractPlayer;
        IMultiScore throughScore = multiContractPlayer;
        Assert.Equal("Ada", throughName.Name);
        Assert.Equal(8, throughScore.Score);

        var combinedLevel = Question(bank, "interfaces-medium-predict-combined-level");
        Assert.Equal("7", CorrectOptionText(combinedLevel));
        ILevel selectedLevel = new FocusLevel();
        Assert.Equal(7, selectedLevel.Value + new StarterLevel().Value);

        var taxThroughContract = Question(bank, "interfaces-medium-predict-tax-through-interface");
        Assert.Equal("50", CorrectOptionText(taxThroughContract));
        IPriceRule priceRule = new TaxRule();
        Assert.Equal(50m, priceRule.Total(40m, 0.25m));

        var returnTypeFix = Question(bank, "interfaces-medium-fix-return-type");
        Assert.Contains("public int Read()", CorrectOptionText(returnTypeFix));
        IScoreReader score = new FixedScoreReader();
        Assert.Equal(7, score.Read());
    }

    private static PracticeQuestion Question(QuestionBankDocument bank, string id) =>
        bank.Questions.Single(question => question.Id == id);

    private static string CorrectOptionText(PracticeQuestion question) =>
        question.Options.Single(option => option.Id == question.CorrectOptionId).Text;

    private static int LargestNonEmpty(int[] scores)
    {
        var largest = scores[0];
        for (var index = 1; index < scores.Length; index++)
            if (scores[index] > largest) largest = scores[index];
        return largest;
    }

    private static bool TryFind(int[] values, int target, out int index)
    {
        for (var current = 0; current < values.Length; current++)
        {
            if (values[current] != target) continue;
            index = current;
            return true;
        }
        index = -1;
        return false;
    }

    private interface IExplicitKey
    {
        string Read();
    }

    private sealed class ExplicitKey : IExplicitKey
    {
        string IExplicitKey.Read() => "gold";
    }

    private interface IDualLabelReader
    {
        string Read();
    }

    private sealed class DualLabelReader : IDualLabelReader
    {
        public string Read() => "class";
        string IDualLabelReader.Read() => "contract";
    }

    private interface IStep
    {
        int Move(int position);
    }

    private sealed class DoubleStep : IStep
    {
        public int Move(int position) => position * 2;
    }

    private interface IStatus
    {
        string Label { get; }
    }

    private sealed class ReadyStatus : IStatus
    {
        public string Label => "Ready";
    }

    private interface IResettable
    {
        void Reset();
    }

    private sealed class ResettableCounter : IResettable
    {
        public int Value { get; private set; } = 1;

        public void Reset() => Value = 0;
    }

    private interface ILevel
    {
        int Value { get; }
    }

    private sealed class FocusLevel : ILevel
    {
        public int Value => 5;
    }

    private sealed class StarterLevel : ILevel
    {
        public int Value => 2;
    }

    private interface IScoreReader
    {
        int Read();
    }

    private sealed class FixedScoreReader : IScoreReader
    {
        public int Read() => 7;
    }

    private interface IMultiName
    {
        string Name { get; }
    }

    private interface IMultiScore
    {
        int Score { get; }
    }

    private sealed class MultiContractPlayer : IMultiName, IMultiScore
    {
        public string Name => "Ada";
        public int Score => 8;
    }

    private interface INameContract
    {
        string Name { get; }
    }

    private sealed record NamedPerson(string Name) : INameContract;

    private sealed record AliasPerson(string Name) : INameContract;

    private interface IMessageFormatterContract
    {
        string Format(string name);
    }

    private sealed class FriendlyMessageFormatter : IMessageFormatterContract
    {
        public string Format(string name) => $"Hello, {name}!";
    }

    private sealed class BracketMessageFormatter : IMessageFormatterContract
    {
        public string Format(string name) => $"[{name}]";
    }

    private interface IPriceRule
    {
        decimal Total(decimal price, decimal taxRate);
    }

    private sealed class TaxRule : IPriceRule
    {
        public decimal Total(decimal price, decimal taxRate) => price + price * taxRate;
    }

    [Fact]
    public void EveryOpenCodePromptHasAReferenceAndReviewCases()
    {
        var bank = LoadBank();
        var questions = bank.Questions.Where(question => question.Type == "write-method").ToList();

        Assert.All(questions, question =>
        {
            Assert.True(
                bank.Questions.Any(candidate =>
                    candidate.Id != question.Id &&
                    candidate.TopicId == question.TopicId &&
                    candidate.Difficulty == question.Difficulty &&
                    candidate.VariantFamily == question.VariantFamily),
                $"{question.Id} needs a retry sibling in the same topic, level, and concept family.");
            Assert.NotEmpty(question.ReferenceSolution);
            Assert.True(question.ReviewCriteria.Count >= 2);
            Assert.True(question.ReferenceCases.Count >= 2);
        });
    }

    [Fact]
    public void ReferenceCasesRequireNonblankDetailsAndUniqueNames()
    {
        var blankDetails = LoadBank();
        blankDetails.Questions.Single(question => question.Id == "linq-hard-write-total-over-threshold")
            .ReferenceCases[0].Expected = "  ";
        Assert.Contains(QuestionBankValidator.Validate(blankDetails), error => error.Contains("reference cases need a nonblank", StringComparison.Ordinal));

        var duplicateName = LoadBank();
        var question = duplicateName.Questions.Single(item => item.Id == "linq-hard-write-total-over-threshold");
        question.ReferenceCases[1].Name = "MIXED-VALUES";
        Assert.Contains(QuestionBankValidator.Validate(duplicateName), error => error.Contains("reference case names must be unique", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProgressIsScopedToTheSignedInAccount()
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<DuoLINQo.Api.Data.AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new DuoLINQo.Api.Data.AppDbContext(options);
        var ada = new DuoLINQo.Api.Models.PracticeSession { UserId = "ada", CompletedAt = DateTimeOffset.UtcNow };
        var grace = new DuoLINQo.Api.Models.PracticeSession { UserId = "grace", CompletedAt = DateTimeOffset.UtcNow };
        db.Users.AddRange(
            new DuoLINQo.Api.Data.AppUser { Id = "ada", UserName = "ada@example.test", Email = "ada@example.test" },
            new DuoLINQo.Api.Data.AppUser { Id = "grace", UserName = "grace@example.test", Email = "grace@example.test" });
        db.PracticeSessions.AddRange(ada, grace);
        db.PracticeAttempts.AddRange(
            new DuoLINQo.Api.Models.PracticeAttempt
            {
                SessionId = ada.Id, Session = ada, UserId = "ada", QuestionId = "q-1", QuestionType = "predict-output",
                Outcome = "incorrect", IsCorrect = false
            },
            new DuoLINQo.Api.Models.PracticeAttempt
            {
                SessionId = ada.Id, Session = ada, UserId = "ada", QuestionId = "q-2", QuestionType = "write-method",
                Outcome = "open-response", IsCorrect = null, ReviewedAt = DateTimeOffset.UtcNow
            },
            new DuoLINQo.Api.Models.PracticeAttempt
            {
                SessionId = grace.Id, Session = grace, UserId = "grace", QuestionId = "q-3", QuestionType = "predict-output",
                Outcome = "correct", IsCorrect = true
            });
        await db.SaveChangesAsync();

        var adaProgress = await ProgressReader.ReadAsync(db, "ada");
        var graceProgress = await ProgressReader.ReadAsync(db, "grace");

        Assert.Equal(new ProgressSummary(1, 1, 1), adaProgress);
        Assert.Equal(new ProgressSummary(1, 0, 1), graceProgress);
    }

    [Fact]
    public void ReferenceBehaviorsMatchRepresentativeAndEdgeCases()
    {
        var bank = LoadBank();

        var sumQuestion = bank.Questions.Single(question => question.Id == "linq-hard-write-total-over-threshold");
        Assert.Equal("25", sumQuestion.ReferenceCases[0].Expected);
        Assert.Equal(25, new[] { 2, 11, 14 }.Where(value => value > 10).Sum());
        Assert.Equal("0", sumQuestion.ReferenceCases[1].Expected);
        Assert.Equal(0, Array.Empty<int>().Where(value => value > 10).Sum());
        Assert.Equal("11", sumQuestion.ReferenceCases[2].Expected);
        Assert.Equal(11, new[] { 10, 11 }.Where(value => value > 10).Sum());

        var evenSumQuestion = bank.Questions.Single(question => question.Id == "linq-hard-write-sum-even-under-limit");
        Assert.Equal("6", evenSumQuestion.ReferenceCases[0].Expected);
        Assert.Equal(6, SumEvenBelow([2, 4, 5, 10], 10));
        Assert.Equal("0", evenSumQuestion.ReferenceCases[1].Expected);
        Assert.Equal(0, SumEvenBelow([1, 3, 8, 10], 8));

        var firstLabelQuestion = bank.Questions.Single(question => question.Id == "methods-easy-write-first-match");
        Assert.Equal("Maple", firstLabelQuestion.ReferenceCases[0].Expected);
        Assert.Equal("Maple", FirstLabel([null, " ", "Maple", "Pine"]));
        Assert.Equal("null", firstLabelQuestion.ReferenceCases[1].Expected);
        Assert.Null(FirstLabel([null, "", "   "]));

        var positiveIndexQuestion = bank.Questions.Single(question => question.Id == "methods-easy-write-first-positive-index");
        Assert.Equal("2", positiveIndexQuestion.ReferenceCases[0].Expected);
        Assert.Equal(2, FirstPositiveIndex([0, -3, 4, 8]));
        Assert.Equal("-1", positiveIndexQuestion.ReferenceCases[1].Expected);
        Assert.Equal(-1, FirstPositiveIndex([-1, 0, -4]));

        var countLabelsQuestion = bank.Questions.Single(question => question.Id == "methods-hard-write-count-words");
        var counts = CountLabels(["Maple", " maple ", "Pine"]);
        Assert.Equal("Maple=2, Pine=1", countLabelsQuestion.ReferenceCases[0].Expected);
        Assert.Equal("Maple=2, Pine=1", string.Join(", ", counts.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}")));
        Assert.Equal("empty dictionary", countLabelsQuestion.ReferenceCases[1].Expected);
        Assert.Empty(CountLabels([null, "  "]));

        var initialsQuestion = bank.Questions.Single(question => question.Id == "methods-hard-write-count-initials");
        var initials = CountInitials(["Maple", " maple ", "Pine"]);
        Assert.Equal("M=2, P=1", initialsQuestion.ReferenceCases[0].Expected);
        Assert.Equal("M=2, P=1", string.Join(", ", initials.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}")));
        Assert.Equal("empty dictionary", initialsQuestion.ReferenceCases[1].Expected);
        Assert.Empty(CountInitials([null, "  "]));

        var averageQuestion = bank.Questions.Single(question => question.Id == "foundations-medium-write-safe-average");
        Assert.Equal("1.5", averageQuestion.ReferenceCases[0].Expected);
        Assert.Equal(1.5d, Average([1, 2]));
        Assert.Equal("null", averageQuestion.ReferenceCases[1].Expected);
        Assert.Null(Average([]));

        var nonEmptyAverageQuestion = bank.Questions.Single(question => question.Id == "foundations-easy-write-average-nonempty");
        Assert.Equal("4", nonEmptyAverageQuestion.ReferenceCases[0].Expected);
        Assert.Equal(4d, Average([2, 4, 6]));
        Assert.Equal("1.5", nonEmptyAverageQuestion.ReferenceCases[1].Expected);
        Assert.Equal(1.5d, Average([1, 2]));
        Assert.Equal("7", nonEmptyAverageQuestion.ReferenceCases[2].Expected);
        Assert.Equal(7d, Average([7]));
        Assert.Equal("2147483647", nonEmptyAverageQuestion.ReferenceCases[3].Expected);
        Assert.Equal((double)int.MaxValue, Average([int.MaxValue, int.MaxValue]));

        var averageZeroQuestion = bank.Questions.Single(question => question.Id == "foundations-medium-write-average-or-zero");
        Assert.Equal("2.5", averageZeroQuestion.ReferenceCases[0].Expected);
        Assert.Equal(2.5d, AverageOrZero([2, 3]));
        Assert.Equal("0", averageZeroQuestion.ReferenceCases[1].Expected);
        Assert.Equal(0d, AverageOrZero([]));

        var ruleQuestion = bank.Questions.Single(question => question.Id == "interfaces-hard-write-price-rule");
        Assert.Equal("15", ruleQuestion.ReferenceCases[0].Expected);
        Assert.Equal(15m, ApplyPriceRule(20m, 5m));
        Assert.Equal("0", ruleQuestion.ReferenceCases[1].Expected);
        Assert.Equal(0m, ApplyPriceRule(5m, 12m));
        Assert.Equal("0", ruleQuestion.ReferenceCases[2].Expected);
        Assert.Equal(0m, ApplyPriceRule(-7m, 3m));

        var cappedRuleQuestion = bank.Questions.Single(question => question.Id == "interfaces-hard-write-capped-price-rule");
        Assert.Equal("75", cappedRuleQuestion.ReferenceCases[0].Expected);
        Assert.Equal(75m, ApplyCappedPriceRule(100m, 40m));
        Assert.Equal("100", cappedRuleQuestion.ReferenceCases[1].Expected);
        Assert.Equal(100m, ApplyCappedPriceRule(100m, -2m));
        Assert.Equal("0", cappedRuleQuestion.ReferenceCases[2].Expected);
        Assert.Equal(0m, ApplyCappedPriceRule(-5m, 2m));

        var taxTotalQuestion = bank.Questions.Single(question => question.Id == "interfaces-medium-write-tax-total");
        IPriceRule taxRule = new TaxRule();
        Assert.Equal("110", taxTotalQuestion.ReferenceCases[0].Expected);
        Assert.Equal(110m, taxRule.Total(100m, 0.1m));
        Assert.Equal("80", taxTotalQuestion.ReferenceCases[1].Expected);
        Assert.Equal(80m, taxRule.Total(80m, 0m));
        Assert.Equal("30", taxTotalQuestion.ReferenceCases[2].Expected);
        Assert.Equal(30m, taxRule.Total(25m, 0.2m));

        var ratioQuestion = bank.Questions.Single(question => question.Id == "foundations-hard-write-safe-ratio");
        Assert.Equal("0.25", ratioQuestion.ReferenceCases[0].Expected);
        Assert.Equal(0.25m, CompletionRatio(1, 4));
        Assert.Equal("null", ratioQuestion.ReferenceCases[1].Expected);
        Assert.Null(CompletionRatio(0, 0));

        var percentQuestion = bank.Questions.Single(question => question.Id == "foundations-hard-write-safe-percent-complete");
        Assert.Equal("25", percentQuestion.ReferenceCases[0].Expected);
        Assert.Equal(25m, PercentComplete(1, 4));
        Assert.Equal("100", percentQuestion.ReferenceCases[1].Expected);
        Assert.Equal(100m, PercentComplete(3, 3));
        Assert.Equal("null", percentQuestion.ReferenceCases[2].Expected);
        Assert.Null(PercentComplete(0, 0));
    }

    [Fact]
    public void DictionaryLookupReferenceCasesDistinguishStoredZeroFromMissingKey()
    {
        var bank = LoadBank();
        var zeroPriceQuestion = bank.Questions.Single(question => question.Id == "methods-medium-predict-zero-price");
        var fixQuestion = bank.Questions.Single(question => question.Id == "methods-medium-fix-zero-price");
        var prices = new Dictionary<string, decimal> { ["FREE"] = 0m };

        Assert.Equal("a", zeroPriceQuestion.CorrectOptionId);
        Assert.Equal("a", fixQuestion.CorrectOptionId);
        Assert.True(prices.TryGetValue("FREE", out var zeroPrice));
        Assert.Equal(0m, zeroPrice);
        Assert.False(prices.TryGetValue("MISSING", out _));
    }

    [Fact]
    public void EasyDictionaryLookupReportsMissesSeparatelyFromOutValues()
    {
        var bank = LoadBank();
        var fillQuestion = bank.Questions.Single(item => item.Id == "methods-easy-fill-try-get-price");
        var missingQuestion = bank.Questions.Single(item => item.Id == "methods-easy-predict-try-get-missing");
        var prices = new Dictionary<string, int> { ["Mia"] = 7 };

        Assert.Equal("b", fillQuestion.CorrectOptionId);
        Assert.Equal("a", missingQuestion.CorrectOptionId);
        Assert.Equal("False: 0", missingQuestion.Options.Single(option => option.Id == missingQuestion.CorrectOptionId).Text);
        Assert.True(prices.TryGetValue("Mia", out var found));
        Assert.Equal(7, found);
        Assert.False(prices.TryGetValue("Zoe", out var missing));
        Assert.Equal(0, missing);
    }

    [Fact]
    public void MethodsEasyCountLoopVariantsMatchRepresentativeAndEdgeCases()
    {
        var bank = LoadBank();
        var above = bank.Questions.Single(question => question.Id == "methods-easy-write-count-above");
        var even = bank.Questions.Single(question => question.Id == "methods-easy-write-count-even");

        Assert.Equal("count-matching-values", above.VariantFamily);
        Assert.Equal(above.VariantFamily, even.VariantFamily);
        Assert.Contains("count++", above.ReferenceSolution);
        Assert.Contains("count++", even.ReferenceSolution);

        Assert.Equal("3", above.ReferenceCases[0].Expected);
        Assert.Equal(3, new[] { 2, 6, 6, 8 }.Count(value => value > 5));
        Assert.Equal("0", above.ReferenceCases[1].Expected);
        Assert.Equal(0, new[] { 2, 5, 1 }.Count(value => value > 5));
        Assert.Equal("0", above.ReferenceCases[2].Expected);
        Assert.Equal(0, Array.Empty<int>().Count(value => value > 5));

        Assert.Equal("2", even.ReferenceCases[0].Expected);
        Assert.Equal(2, new[] { 3, 4, 6, 7 }.Count(value => value % 2 == 0));
        Assert.Equal("1", even.ReferenceCases[1].Expected);
        Assert.Equal(1, new[] { -2, 1, 5 }.Count(value => value % 2 == 0));
        Assert.Equal("0", even.ReferenceCases[2].Expected);
        Assert.Equal(0, Array.Empty<int>().Count(value => value % 2 == 0));
    }

    [Fact]
    public void MediumDictionaryTryAddPreservesExistingEntriesAndAddsMissingOnes()
    {
        var bank = LoadBank();
        var existingKeyQuestion = bank.Questions.Single(item => item.Id == "methods-medium-predict-try-add-existing");
        var overwriteQuestion = bank.Questions.Single(item => item.Id == "methods-medium-fix-try-add-overwrite");
        var scores = new Dictionary<string, int> { ["Mia"] = 7 };

        Assert.Equal("b", existingKeyQuestion.CorrectOptionId);
        Assert.Equal("False: 7", CorrectOptionText(existingKeyQuestion));
        Assert.Equal("a", overwriteQuestion.CorrectOptionId);
        Assert.Contains("TryAdd", CorrectOptionText(overwriteQuestion));
        Assert.False(scores.TryAdd("Mia", 10));
        Assert.Equal(7, scores["Mia"]);
        Assert.True(scores.TryAdd("Noah", 5));
        Assert.Equal(5, scores["Noah"]);
    }

    [Fact]
    public void FoundationsNullCoalescingReferenceHandlesNullAndExistingValues()
    {
        var bank = LoadBank();
        var predict = bank.Questions.Single(item => item.Id == "foundations-medium-predict-null-fallback");
        var fix = bank.Questions.Single(item => item.Id == "foundations-medium-fix-null-fallback");
        string? missing = null;
        string? existing = "Ada";

        Assert.Equal("a", predict.CorrectOptionId);
        Assert.Equal("Guest", CorrectOptionText(predict));
        Assert.Equal("a", fix.CorrectOptionId);
        Assert.Contains("name ??", CorrectOptionText(fix));
        Assert.Equal("Guest", missing ?? "Guest");
        Assert.Equal("Ada", existing ?? "Guest");
    }

    [Fact]
    public void FoundationsSafeRemovalReferenceMatchesSnapshotBehavior()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "foundations-medium-predict-safe-removal");
        var values = new List<int> { 1, 2, 2, 3 };
        var matches = values.Where(value => value == 2).ToList();
        foreach (var match in matches) values.Remove(match);

        Assert.Equal("a", question.CorrectOptionId);
        Assert.Equal("1, 3", question.Options.Single(option => option.Id == question.CorrectOptionId).Text);
        Assert.Equal("1, 3", string.Join(", ", values));
    }

    [Fact]
    public void StretchQuestionReferencesMatchCSharpBehavior()
    {
        var bank = LoadBank();

        var filteredTotal = bank.Questions.Single(item => item.Id == "linq-hard-predict-filtered-total");
        var total = new[] { -3, 2, 3, 5 }
            .Where(value => value >= 3)
            .Select(value => value * 2)
            .Sum();
        Assert.Equal("a", filteredTotal.CorrectOptionId);
        Assert.Equal("16", CorrectOptionText(filteredTotal));
        Assert.Equal(16, total);

        var outParameter = bank.Questions.Single(item => item.Id == "methods-hard-fix-out-parameter-default");
        Assert.Contains("index = -1", CorrectOptionText(outParameter));
        Assert.DoesNotContain("sentinel", string.Join(" ", outParameter.Hints));
        Assert.False(TryFind([4, 7, 4], 9, out var missingIndex));
        Assert.Equal(-1, missingIndex);

        var explicitDispatch = bank.Questions.Single(item => item.Id == "interfaces-hard-predict-explicit-dispatch");
        IDualLabelReader throughContract = new DualLabelReader();
        var throughClass = new DualLabelReader();
        Assert.Equal("a", explicitDispatch.CorrectOptionId);
        Assert.Equal("contract, class", CorrectOptionText(explicitDispatch));
        Assert.Equal("contract", throughContract.Read());
        Assert.Equal("class", throughClass.Read());

        var positiveParse = bank.Questions.Single(item => item.Id == "foundations-hard-fix-positive-parse");
        Assert.Contains("&&", CorrectOptionText(positiveParse));
        Assert.False(IsPositiveInteger("0"));
        Assert.False(IsPositiveInteger("not a number"));
        Assert.True(IsPositiveInteger("12"));
    }

    [Fact]
    public void MethodsHardFirstMaximumIndexPreservesEarliestTieAndHandlesEmptyInput()
    {
        var bank = LoadBank();
        var write = bank.Questions.Single(item => item.Id == "methods-hard-write-first-maximum-index");
        var fix = bank.Questions.Single(item => item.Id == "methods-hard-fix-maximum-tie");

        Assert.Equal("first-maximum-index", write.VariantFamily);
        Assert.Equal(write.VariantFamily, fix.VariantFamily);
        Assert.Equal("write-method", write.Type);
        Assert.Equal("fix-bug", fix.Type);
        Assert.Equal("Replace >= with >.", CorrectOptionText(fix));

        Assert.Equal("1", write.ReferenceCases[0].Expected);
        Assert.Equal(1, FirstMaximumIndex([4, 9, 9, 2]));
        Assert.Equal("1", write.ReferenceCases[1].Expected);
        Assert.Equal(1, FirstMaximumIndex([-8, -3, -3]));
        Assert.Equal("-1", write.ReferenceCases[2].Expected);
        Assert.Equal(-1, FirstMaximumIndex([]));

        var tiedScores = new[] { 8, 12, 12, 5 };
        var buggyIndex = 0;
        for (var i = 1; i < tiedScores.Length; i++)
            if (tiedScores[i] >= tiedScores[buggyIndex]) buggyIndex = i;

        Assert.Equal(2, buggyIndex);
        Assert.Equal(1, FirstMaximumIndex(tiedScores));
    }

    [Fact]
    public void CappedPricePromptStatesHowNegativeInputsAreHandled()
    {
        var bank = LoadBank();
        var question = bank.Questions.Single(item => item.Id == "interfaces-hard-write-capped-price-rule");

        Assert.True(question.Prompt.Contains("negative prices", StringComparison.OrdinalIgnoreCase));
        Assert.True(question.Prompt.Contains("negative discounts", StringComparison.OrdinalIgnoreCase));
        Assert.True(question.Prompt.Contains("one quarter", StringComparison.OrdinalIgnoreCase));
    }

    private static int FirstMaximumIndex(IReadOnlyList<int> scores)
    {
        if (scores.Count == 0) return -1;
        var bestIndex = 0;
        for (var i = 1; i < scores.Count; i++)
            if (scores[i] > scores[bestIndex]) bestIndex = i;
        return bestIndex;
    }

    private interface ITextSourceContract
    {
        string Read();
    }

    private interface IResettableTextSourceContract : ITextSourceContract
    {
        void Reset();
    }

    private sealed class MemoryTextSourceContract : IResettableTextSourceContract
    {
        private string message = "ready";

        public string Read() => message;

        public void Reset() => message = "";
    }

    private static bool ProcessOwnedResource(IDisposable resource, bool hasValue, Action work)
    {
        using (resource)
        {
            if (!hasValue) return false;
            work();
            return true;
        }
    }

    private static int ParseIntegerOrZero(string raw) =>
        int.TryParse(raw, out var value) ? value : 0;

    private static bool IsPositiveInteger(string raw) =>
        int.TryParse(raw, out var value) && value > 0;

    private static string? FirstLabel(IEnumerable<string?> labels) =>
        labels.FirstOrDefault(label => !string.IsNullOrWhiteSpace(label));

    private static int SumEvenBelow(IEnumerable<int> values, int limit) =>
        values.Where(value => value % 2 == 0 && value < limit).Sum();

    private static int FirstPositiveIndex(IReadOnlyList<int> values)
    {
        for (var index = 0; index < values.Count; index++)
            if (values[index] > 0) return index;
        return -1;
    }

    private static Dictionary<string, int> CountLabels(IEnumerable<string?> labels)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in labels)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            var key = value.Trim();
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        return counts;
    }

    private static Dictionary<char, int> CountInitials(IEnumerable<string?> labels)
    {
        var counts = new Dictionary<char, int>();
        foreach (var label in labels)
        {
            if (string.IsNullOrWhiteSpace(label)) continue;
            var initial = char.ToUpperInvariant(label.Trim()[0]);
            counts[initial] = counts.GetValueOrDefault(initial) + 1;
        }
        return counts;
    }

    private static double? Average(IReadOnlyCollection<int> values) =>
        values.Count == 0 ? null : values.Average(value => (double)value);

    private static double AverageOrZero(IReadOnlyCollection<int> values) =>
        values.Count == 0 ? 0 : values.Average(value => (double)value);

    private static decimal ApplyPriceRule(decimal price, decimal discount) =>
        Math.Max(0m, Math.Max(0m, price) - Math.Max(0m, discount));

    private static decimal ApplyCappedPriceRule(decimal price, decimal discount)
    {
        var safePrice = Math.Max(0m, price);
        var safeDiscount = Math.Max(0m, discount);
        return safePrice - Math.Min(safeDiscount, safePrice / 4m);
    }

    private static decimal? CompletionRatio(int completed, int total) =>
        total == 0 ? null : (decimal)completed / total;

    private static decimal? PercentComplete(int completed, int total) =>
        total == 0 ? null : (decimal)completed * 100m / total;
    private interface IShortNameContract
    {
        string Format();
    }

    private interface IReportNameContract
    {
        string Format();
    }

    private sealed class MultiExplicitFormat : IShortNameContract, IReportNameContract
    {
        string IShortNameContract.Format() => "short";
        string IReportNameContract.Format() => "report";
    }

    private interface INameWriterContract
    {
        string Write(string name);
    }

    private sealed class ExplicitNameWriter : INameWriterContract
    {
        string INameWriterContract.Write(string name) => $"Name: {name}";
    }

}
