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
        var take = Math.Min(requestedCount, candidates.Count);

        while (result.Count < take)
        {
            var index = candidates.FindIndex(question => !usedTypes.Contains(question.Type));
            if (index < 0) index = 0;
            var next = candidates[index];
            result.Add(next);
            usedTypes.Add(next.Type);
            candidates.RemoveAt(index);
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
