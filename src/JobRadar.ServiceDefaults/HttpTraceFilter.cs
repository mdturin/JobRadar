namespace Microsoft.Extensions.Hosting;

/// <summary>Keeps outgoing calls that carry a secret in their URL out of traces (the span's url.full would expose it).</summary>
public static class HttpTraceFilter
{
    private const string TelegramHost = "api.telegram.org";

    public static bool ShouldTrace(HttpRequestMessage request) =>
        !string.Equals(request.RequestUri?.Host, TelegramHost, StringComparison.OrdinalIgnoreCase);
}
