namespace ContabilDesk.Core.Entities;

public sealed class ProcessingRun
{
    public int Id { get; set; }

    public int PeriodId { get; set; }

    public RunKind Kind { get; set; }

    public RunOrigin Origin { get; set; }

    public DateTime ExecutedAt { get; set; }

    public bool IsSuccess { get; set; }

    public long DurationMilliseconds { get; set; }

    public string Message { get; set; } = string.Empty;

    public ProcessingRun Clone() => (ProcessingRun)MemberwiseClone();
}
