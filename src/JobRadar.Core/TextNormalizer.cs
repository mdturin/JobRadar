using System.Text.RegularExpressions;

namespace JobRadar.Core;

/// <summary>Normalises job text so the same job from different postings compares equal.</summary>
public static partial class TextNormalizer
{
    public static string NormalizeTitle(string title)
    {
        var lower = title.ToLowerInvariant();
        var withoutTags = GenderTag().Replace(lower, " ");
        return CollapseWhitespace(withoutTags);
    }

    public static string NormalizeCompany(string company)
    {
        var lower = CollapseWhitespace(company.ToLowerInvariant());
        var withoutLegalForm = TrailingLegalForm().Replace(lower, string.Empty);
        var withoutPunctuation = withoutLegalForm.Replace(",", " ").Replace(".", " ");
        return CollapseWhitespace(withoutPunctuation);
    }

    public static string NormalizeCity(string? city)
    {
        if (string.IsNullOrWhiteSpace(city))
        {
            return string.Empty;
        }

        var lower = city.Trim().ToLowerInvariant();
        var cut = lower.IndexOfAny([',', '/', '(']);
        return CollapseWhitespace(cut >= 0 ? lower[..cut] : lower);
    }

    private static string CollapseWhitespace(string value) => Whitespace().Replace(value, " ").Trim();

    [GeneratedRegex(@"\(?\b(?:m|w|f|d|x|div|gn\*?)(?:\s*[/|,]\s*(?:m|w|f|d|x|div))+\b\)?|\((?:all genders?|gn\*?)\)", RegexOptions.CultureInvariant)]
    private static partial Regex GenderTag();

    [GeneratedRegex(@"\s*(?:gmbh\s*&\s*co\.?\s*kg|ug\s*\(haftungsbeschränkt\)|gmbh|mbh|ag|se|kg|e\.v\.|inc\.?|ltd\.?)$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingLegalForm();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
