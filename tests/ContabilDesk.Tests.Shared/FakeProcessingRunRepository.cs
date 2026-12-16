using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeProcessingRunRepository : IProcessingRunRepository
{
    private readonly List<ProcessingRun> _runs = [];
    private int _nextId = 1;

    public IReadOnlyList<ProcessingRun> Stored => _runs;

    public Exception? FailWith { get; set; }

    public Task<IReadOnlyList<ProcessingRun>> ListAsync(int limit)
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<ProcessingRun>>(_runs.OrderByDescending(run => run.Id).Take(limit).Select(run => run.Clone()).ToList());
    }

    public Task AddAsync(ProcessingRun run)
    {
        ThrowIfFailing();
        run.Id = _nextId++;
        _runs.Add(run.Clone());
        return Task.CompletedTask;
    }

    private void ThrowIfFailing()
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }
}
