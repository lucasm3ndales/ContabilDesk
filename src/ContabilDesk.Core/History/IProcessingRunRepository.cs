using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.History;

public interface IProcessingRunRepository
{
    Task<IReadOnlyList<ProcessingRun>> ListAsync(int limit);

    Task AddAsync(ProcessingRun run);
}
