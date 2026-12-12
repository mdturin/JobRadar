namespace JobRadar.Core;

/// <summary>Case-insensitive keyword search that respects word boundaries at alphanumeric keyword edges.</summary>
public static class KeywordMatcher
{
    public static bool Contains(string text, string keyword)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(keyword))
        {
            return false;
        }

        var checkStart = char.IsLetterOrDigit(keyword[0]);
        var checkEnd = char.IsLetterOrDigit(keyword[^1]);
        var index = text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
        while (index >= 0)
        {
            var end = index + keyword.Length;
            var startOk = !checkStart || index == 0 || !char.IsLetterOrDigit(text[index - 1]);
            var endOk = !checkEnd || end == text.Length || !char.IsLetterOrDigit(text[end]);
            if (startOk && endOk)
            {
                return true;
            }

            index = text.IndexOf(keyword, index + 1, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
