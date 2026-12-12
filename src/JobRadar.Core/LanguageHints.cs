using System.Text.RegularExpressions;

namespace JobRadar.Core;

/// <summary>Guesses whether a job can be done in English.</summary>
public static partial class LanguageHints
{
    private static readonly HashSet<string> EnglishStopwords = new(StringComparer.OrdinalIgnoreCase)
        { "the", "and", "you", "with", "for", "our", "we", "will" };

    private static readonly HashSet<string> GermanStopwords = new(StringComparer.OrdinalIgnoreCase)
        { "der", "die", "und", "wir", "mit", "für", "sie", "ist" };

    public static bool IsEnglishFriendly(JobPosting job)
    {
        if (KeywordMatcher.Contains(job.Title, "English"))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(job.Description))
        {
            return false;
        }

        var words = Word().Matches(job.Description).Select(m => m.Value).ToList();
        var english = words.Count(EnglishStopwords.Contains);
        var german = words.Count(GermanStopwords.Contains);
        return english > german;
    }

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
