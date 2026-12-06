using DuoLINQo.Api.QuestionBank;

namespace DuoLINQo.Api.Services;

public static class SessionPlanner
{
    public static IReadOnlyList<PracticeQuestion> Select(
        IEnumerable<PracticeQuestion> source,
        IReadOnlyList<string> recentlySeenNewestFirst,
        int requestedCount = 5,
        Random? random = null)
    {
        random ??= Random.Shared;
        var pool = source.DistinctBy(question => question.Id).ToList();
        var recentRank = recentlySeenNewestFirst
            .Select((id, index) => new { id, index })
            .ToDictionary(item => item.id, item => item.index, StringComparer.Ordinal);
        var fresh = pool.Where(question => !recentRank.ContainsKey(question.Id)).ToList();
        var old = pool.Where(question => recentRank.ContainsKey(question.Id))
            .OrderByDescending(question => recentRank[question.Id])
            .ToList();
        Shuffle(fresh, random);
        var candidates = fresh.Concat(old).ToList();
        var result = new List<PracticeQuestion>();
        var usedTypes = new HashSet<string>(StringComparer.Ordinal);
        var usedConcepts = new HashSet<(string TopicId, string VariantFamily)>();
        var topicCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var take = Math.Min(requestedCount, candidates.Count);

        while (result.Count < take)
        {
            var available = candidates.ToList();

            var unusedTypes = available.Where(question => !usedTypes.Contains(question.Type)).ToList();
            if (unusedTypes.Count > 0)
            {
                var typeFrequencies = unusedTypes
                    .GroupBy(question => question.Type, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
                var rarestTypeFrequency = typeFrequencies.Values.Min();
                available = unusedTypes
                    .Where(question => typeFrequencies[question.Type] == rarestTypeFrequency)
                    .ToList();
            }

            var newConcepts = available.Where(question => !usedConcepts.Contains((question.TopicId, question.VariantFamily))).ToList();
            if (newConcepts.Count > 0) available = newConcepts;

            // Keep fresh cards when they preserve the available style and concept variety.
            var freshAvailable = available.Where(question => !recentRank.ContainsKey(question.Id)).ToList();
            if (freshAvailable.Count > 0) available = freshAvailable;

            var fewestFromTopic = available.Min(question => topicCounts.GetValueOrDefault(question.TopicId));
            available = available.Where(question => topicCounts.GetValueOrDefault(question.TopicId) == fewestFromTopic).ToList();

            var next = available[0];
            result.Add(next);
            usedTypes.Add(next.Type);
            usedConcepts.Add((next.TopicId, next.VariantFamily));
            topicCounts[next.TopicId] = topicCounts.GetValueOrDefault(next.TopicId) + 1;
            candidates.Remove(next);
        }
        return result;
    }

    private static void Shuffle<T>(IList<T> values, Random random)
    {
        for (var index = values.Count - 1; index > 0; index--)
        {
            var swap = random.Next(index + 1);
            (values[index], values[swap]) = (values[swap], values[index]);
        }
    }
}
