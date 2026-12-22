namespace JobRadar.Sources.Boards;

/// <summary>Turns the country names and codes that job boards use into ISO 3166-1 alpha-2 codes.</summary>
public static class CountryNames
{
    private static readonly char[] SegmentSeparators = [',', '(', ')', '/', '-', '–'];

    private static readonly Dictionary<string, string> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Germany"] = "DE", ["Deutschland"] = "DE",
        ["Netherlands"] = "NL", ["The Netherlands"] = "NL", ["Nederland"] = "NL",
        ["United Kingdom"] = "GB", ["UK"] = "GB", ["Great Britain"] = "GB", ["England"] = "GB", ["Scotland"] = "GB",
        ["Wales"] = "GB", ["Northern Ireland"] = "GB",
        ["Sweden"] = "SE", ["Sverige"] = "SE",
        ["Austria"] = "AT", ["Belgium"] = "BE", ["Bulgaria"] = "BG", ["Croatia"] = "HR", ["Cyprus"] = "CY",
        ["Czech Republic"] = "CZ", ["Czechia"] = "CZ", ["Denmark"] = "DK", ["Danmark"] = "DK", ["Estonia"] = "EE", ["Finland"] = "FI",
        ["France"] = "FR", ["Greece"] = "GR", ["Hungary"] = "HU", ["Iceland"] = "IS", ["Ireland"] = "IE", ["Italy"] = "IT",
        ["Latvia"] = "LV", ["Lithuania"] = "LT", ["Luxembourg"] = "LU", ["Malta"] = "MT", ["Norway"] = "NO", ["Norge"] = "NO", ["Poland"] = "PL",
        ["Portugal"] = "PT", ["Romania"] = "RO", ["Serbia"] = "RS", ["Slovakia"] = "SK", ["Slovenia"] = "SI", ["Spain"] = "ES",
        ["Switzerland"] = "CH", ["Turkey"] = "TR", ["Türkiye"] = "TR", ["Ukraine"] = "UA",
        ["United States"] = "US", ["United States of America"] = "US", ["USA"] = "US", ["US"] = "US",
        ["Canada"] = "CA", ["Mexico"] = "MX", ["Brazil"] = "BR", ["Argentina"] = "AR", ["Colombia"] = "CO",
        ["Australia"] = "AU", ["New Zealand"] = "NZ", ["Singapore"] = "SG", ["Malaysia"] = "MY", ["Philippines"] = "PH",
        ["Vietnam"] = "VN", ["Thailand"] = "TH", ["Indonesia"] = "ID", ["Japan"] = "JP", ["South Korea"] = "KR", ["China"] = "CN",
        ["Hong Kong"] = "HK", ["India"] = "IN", ["Pakistan"] = "PK", ["Bangladesh"] = "BD", ["Sri Lanka"] = "LK",
        ["United Arab Emirates"] = "AE", ["UAE"] = "AE", ["Saudi Arabia"] = "SA", ["Israel"] = "IL", ["Egypt"] = "EG",
        ["South Africa"] = "ZA", ["Nigeria"] = "NG", ["Kenya"] = "KE",
    };

    /// <summary>Reads a field that holds only a country, as a name or a two-letter code.</summary>
    public static string? ToCode(string? country)
    {
        var value = country?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (Codes.TryGetValue(value, out var code))
        {
            return code;
        }

        return value.Length == 2 && value.All(char.IsAsciiLetter) ? value.ToUpperInvariant() : null;
    }

    /// <summary>
    /// Finds a country name in free text such as "London, UK". Unknown two-letter parts are ignored, because
    /// "San Francisco, CA" is not in Canada.
    /// </summary>
    public static string? FindInText(string? location) =>
        location?
            .Split(SegmentSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Reverse()
            .Select(part => Codes.GetValueOrDefault(part))
            .FirstOrDefault(code => code is not null);
}
