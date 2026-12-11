using ContabilDesk.Core.Registry;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeCnpjLookup : ICnpjLookup
{
    private readonly List<string> _calls = [];

    public CnpjLookupResult Result { get; set; } = CnpjLookupResult.NotFound();

    public Exception? FailWith { get; set; }

    public TaskCompletionSource? Gate { get; set; }

    public IReadOnlyList<string> Calls => _calls;

    public async Task<CnpjLookupResult> LookupAsync(string cnpj, CancellationToken cancellationToken = default)
    {
        _calls.Add(cnpj);

        if (Gate is not null)
        {
            await Gate.Task;
        }

        if (FailWith is not null)
        {
            throw FailWith;
        }

        return Result;
    }
}
