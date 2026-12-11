namespace ContabilDesk.Core.Companies;

public sealed class SaveResult
{
    private SaveResult(IReadOnlyList<ValidationError> errors)
    {
        Errors = errors;
    }

    public IReadOnlyList<ValidationError> Errors { get; }

    public bool IsSuccess => Errors.Count == 0;

    public static SaveResult Success() => new([]);

    public static SaveResult Failure(IReadOnlyList<ValidationError> errors) => new(errors);
}
