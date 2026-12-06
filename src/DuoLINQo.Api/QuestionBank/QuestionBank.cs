using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DuoLINQo.Api.QuestionBank;

public sealed class QuestionBankDocument
{
    public string BankVersion { get; set; } = "";
    public int SchemaVersion { get; set; }
    public List<TopicDefinition> Topics { get; set; } = [];
    public List<PracticeQuestion> Questions { get; set; } = [];
}

public sealed class TopicDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Color { get; set; } = "";
}

public sealed class PracticeQuestion
{
    public string Id { get; set; } = "";
    public string TopicId { get; set; } = "";
    public string Difficulty { get; set; } = "";
    public string Type { get; set; } = "";
    public string VariantFamily { get; set; } = "";
    public string? SourceTemplate { get; set; }
    public List<string> Tags { get; set; } = [];
    public string Title { get; set; } = "";
    public string Prompt { get; set; } = "";
    public string? Code { get; set; }
    public List<QuestionOption> Options { get; set; } = [];
    public string? CorrectOptionId { get; set; }
    public List<string> Hints { get; set; } = [];
    public string Explanation { get; set; } = "";
    public string ReferenceSolution { get; set; } = "";
    public List<string> ReviewCriteria { get; set; } = [];
    public List<ReferenceCase> ReferenceCases { get; set; } = [];
}

public sealed class QuestionOption
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
}

public sealed class ReferenceCase
{
    public string Name { get; set; } = "";
    public string Input { get; set; } = "";
    public string Expected { get; set; } = "";
}

public static class QuestionBankLoader
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static QuestionBankDocument Load(string path)
    {
        var json = File.ReadAllText(path);
        var bank = JsonSerializer.Deserialize<QuestionBankDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("The question bank is empty or unreadable.");
        var errors = QuestionBankValidator.Validate(bank);
        if (errors.Count > 0)
            throw new InvalidDataException("Question bank validation failed: " + string.Join("; ", errors));
        return bank;
    }
}

public static class QuestionBankValidator
{
    private static readonly HashSet<string> TopicsAllowed = ["linq", "methods", "interfaces", "foundations"];
    private static readonly HashSet<string> DifficultiesAllowed = ["easy", "medium", "hard"];
    private static readonly HashSet<string> TypesAllowed = ["predict-output", "fill-blank", "fix-bug", "write-method"];

    public static List<string> Validate(QuestionBankDocument bank)
    {
        var errors = new List<string>();
        if (bank.SchemaVersion != 1) errors.Add("schemaVersion must be 1");
        if (string.IsNullOrWhiteSpace(bank.BankVersion)) errors.Add("bankVersion is required");
        if (bank.Questions.Count == 0) errors.Add("at least one question is required");
        if (bank.Topics.Select(topic => topic.Id).Distinct(StringComparer.Ordinal).Count() != bank.Topics.Count)
            errors.Add("topic ids must be unique");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var prompts = new HashSet<string>(StringComparer.Ordinal);
        var contentFingerprints = new HashSet<string>(StringComparer.Ordinal);
        foreach (var question in bank.Questions)
        {
            var prefix = string.IsNullOrWhiteSpace(question.Id) ? "question" : question.Id;
            if (string.IsNullOrWhiteSpace(question.Id) || !ids.Add(question.Id))
                errors.Add($"{prefix}: id is blank or duplicated");
            if (!TopicsAllowed.Contains(question.TopicId) || !bank.Topics.Any(topic => topic.Id == question.TopicId))
                errors.Add($"{prefix}: unknown topic");
            if (!DifficultiesAllowed.Contains(question.Difficulty)) errors.Add($"{prefix}: invalid difficulty");
            if (!TypesAllowed.Contains(question.Type)) errors.Add($"{prefix}: invalid question type");
            if (question.Type == "fill-blank" && !(question.Code?.Contains("___", StringComparison.Ordinal) ?? false))
                errors.Add($"{prefix}: fill-blank question needs a visible blank marker in code");
            if (string.IsNullOrWhiteSpace(question.VariantFamily)) errors.Add($"{prefix}: variantFamily is required");
            if (question.Tags.Count == 0 || question.Tags.Any(string.IsNullOrWhiteSpace)) errors.Add($"{prefix}: tags are required");
            if (question.Tags.Distinct(StringComparer.Ordinal).Count() != question.Tags.Count)
                errors.Add($"{prefix}: tags must not repeat");
            if (string.IsNullOrWhiteSpace(question.Title) || string.IsNullOrWhiteSpace(question.Prompt))
                errors.Add($"{prefix}: title and prompt are required");
            if (question.Hints.Count < 2 || question.Hints.Any(string.IsNullOrWhiteSpace))
                errors.Add($"{prefix}: provide at least two ordered hints");
            if (string.IsNullOrWhiteSpace(question.Explanation) || string.IsNullOrWhiteSpace(question.ReferenceSolution))
                errors.Add($"{prefix}: explanation and reference solution are required");

            var promptKey = Normalize(question.Prompt);
            if (!prompts.Add(promptKey)) errors.Add($"{prefix}: duplicate prompt across the bank");
            if (!contentFingerprints.Add(ContentFingerprint(question)))
                errors.Add($"{prefix}: duplicate practice content");

            if (question.Type == "write-method")
            {
                if (question.Options.Count != 0 || question.CorrectOptionId is not null)
                    errors.Add($"{prefix}: open code prompts cannot have a graded choice");
                if (question.ReviewCriteria.Count < 2)
                    errors.Add($"{prefix}: open code prompts need at least two review criteria");
                if (question.ReferenceCases.Count < 2)
                    errors.Add($"{prefix}: open code prompts need representative and edge reference cases");
                var referenceCaseNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var referenceCase in question.ReferenceCases)
                {
                    if (referenceCase is null || string.IsNullOrWhiteSpace(referenceCase.Name) || referenceCase.Name.Trim().Length < 2
                        || string.IsNullOrWhiteSpace(referenceCase.Input) || string.IsNullOrWhiteSpace(referenceCase.Expected))
                    {
                        errors.Add($"{prefix}: reference cases need a nonblank name, input, and expected result");
                        continue;
                    }
                    if (!referenceCaseNames.Add(Normalize(referenceCase.Name)))
                        errors.Add($"{prefix}: reference case names must be unique");
                }
            }
            else
            {
                if (question.Options.Count < 3 || question.CorrectOptionId is null)
                    errors.Add($"{prefix}: objective questions need choices and one correctOptionId");
                if (question.Options.Select(option => option.Id).Distinct(StringComparer.Ordinal).Count() != question.Options.Count)
                    errors.Add($"{prefix}: option ids must be unique");
                if (question.Options.Select(option => NormalizeChoice(option.Text)).Distinct(StringComparer.Ordinal).Count() != question.Options.Count)
                    errors.Add($"{prefix}: choices contain duplicate wording and may be ambiguous");
                if (question.CorrectOptionId is not null && question.Options.All(option => option.Id != question.CorrectOptionId))
                    errors.Add($"{prefix}: correctOptionId does not match a choice");
            }
        }
        foreach (var family in bank.Questions.GroupBy(question => new { question.TopicId, question.VariantFamily, question.Difficulty }))
        {
            if (family.Count() < 2)
                errors.Add($"{family.Key.TopicId}/{family.Key.VariantFamily}/{family.Key.Difficulty}: variantFamily must include a sibling at the same difficulty for focused retries");
        }
        return errors;
    }

    private static string Normalize(string value) =>
        string.Concat(value.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private static string NormalizeChoice(string value) =>
        string.Concat(value.Where(character => !char.IsWhiteSpace(character)));

    private static string NormalizeQuestionCode(PracticeQuestion question)
    {
        if (string.IsNullOrWhiteSpace(question.Code)) return Normalize(question.Prompt);
        var code = question.Code.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        return question.Type == "fill-blank" ? Regex.Replace(code, "_{3,}", "___") : code;
    }

    private static string ContentFingerprint(PracticeQuestion question)
    {
        var correctAnswer = question.Type == "write-method"
            ? question.ReferenceSolution.Trim()
            : question.Options.FirstOrDefault(option => option.Id == question.CorrectOptionId)?.Text.Trim() ?? "";
        var fingerprint = new
        {
            question.Type,
            code = NormalizeQuestionCode(question),
            correctAnswer,
            reviewCriteria = question.ReviewCriteria.OrderBy(value => value, StringComparer.Ordinal).ToArray(),
            referenceCases = question.ReferenceCases.OrderBy(value => value.Name, StringComparer.Ordinal)
                .Select(value => new { value.Name, value.Input, value.Expected }).ToArray()
        };
        return JsonSerializer.Serialize(fingerprint);
    }
}
