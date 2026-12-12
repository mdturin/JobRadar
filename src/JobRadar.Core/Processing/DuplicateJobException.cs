namespace JobRadar.Core.Processing;

/// <summary>Thrown when a job with the same source and source id is already stored.</summary>
public sealed class DuplicateJobException(string source, string sourceId)
    : Exception($"Job {source}/{sourceId} is already stored.")
{
    public string JobSource { get; } = source;
    public string SourceId { get; } = sourceId;
}
