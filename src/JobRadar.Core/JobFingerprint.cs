using System.Security.Cryptography;
using System.Text;

namespace JobRadar.Core;

/// <summary>Identifies the same job across postings and sources.</summary>
public static class JobFingerprint
{
    public static string Compute(string company, string title, string? city)
    {
        var key = $"{TextNormalizer.NormalizeCompany(company)}|{TextNormalizer.NormalizeTitle(title)}|{TextNormalizer.NormalizeCity(city)}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexStringLower(hash);
    }
}
