namespace JobRadar.Core.Processing;

public enum ProcessOutcome
{
    Stored,
    StoredAndAlerted,
    AlreadySeen,
    AlertRetried,
    Duplicate,
    DuplicateAlerted,
}
