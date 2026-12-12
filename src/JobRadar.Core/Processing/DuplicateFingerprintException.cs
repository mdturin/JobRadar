namespace JobRadar.Core.Processing;

/// <summary>Thrown when another primary job with the same fingerprint was stored first (a race between workers).</summary>
public sealed class DuplicateFingerprintException(string fingerprint)
    : Exception($"A primary job with fingerprint {fingerprint} is already stored.")
{
    public string Fingerprint { get; } = fingerprint;
}
