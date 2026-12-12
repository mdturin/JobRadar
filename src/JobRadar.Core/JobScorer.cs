namespace JobRadar.Core;

/// <summary>Rule-based scoring of a job against <see cref="FilterOptions"/>.</summary>
public sealed class JobScorer(FilterOptions options)
{
    private const int BaseScore = 50;
    private const int BonusStep = 10;
    private const int MaxScore = 100;

    public MatchResult Score(JobPosting job)
    {
        var text = job.Title + "\n" + job.Description;

        // Exclude names a job type (Werkstudent, Ausbildung...), which is in the title. Descriptions use the same words
        // in ordinary requirement lines ("oder vergleichbare Ausbildung"), so they are not checked.
        var excluded = options.Exclude.FirstOrDefault(k => KeywordMatcher.Contains(job.Title, k));
        if (excluded is not null)
        {
            return NoMatch($"excluded: {excluded}");
        }

        var mustHits = options.Must.Where(k => KeywordMatcher.Contains(text, k)).ToList();
        if (mustHits.Count == 0)
        {
            return NoMatch("no must keyword");
        }

        var location = LocationReason(job);
        if (location is null)
        {
            return NoMatch($"location: {job.City}");
        }

        var bonusHits = options.Bonus
            .Where(k => KeywordMatcher.Contains(text, k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var score = Math.Min(MaxScore, BaseScore + (BonusStep * bonusHits.Count));

        List<string> reasons = [.. mustHits.Select(k => $"must: {k}"), .. bonusHits.Select(k => $"bonus: {k}"), location];
        return new MatchResult(score >= options.Threshold, score, reasons);
    }

    private string? LocationReason(JobPosting job)
    {
        if (options.Cities.Length == 0)
        {
            return job.IsRemote ? "remote" : $"location: {job.City}";
        }

        var city = TextNormalizer.NormalizeCity(job.City);
        if (city.Length > 0 && options.Cities.Any(c => TextNormalizer.NormalizeCity(c) == city))
        {
            return $"location: {job.City}";
        }

        return job.IsRemote && options.AllowRemote ? "remote" : null;
    }

    private static MatchResult NoMatch(string reason) => new(false, 0, [reason]);
}
