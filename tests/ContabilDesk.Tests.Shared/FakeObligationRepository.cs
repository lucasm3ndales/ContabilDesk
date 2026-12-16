using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeObligationRepository : IObligationRepository
{
    private readonly List<ObligationDelivery> _deliveries = [];
    private int _nextId = 1;

    public IReadOnlyList<ObligationDelivery> Stored => _deliveries;

    public Exception? FailWith { get; set; }

    public Task<IReadOnlyList<ObligationDelivery>> ListAsync(int periodId)
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<ObligationDelivery>>(_deliveries.Where(delivery => delivery.PeriodId == periodId).Select(delivery => delivery.Clone()).ToList());
    }

    public Task SaveAsync(ObligationDelivery delivery)
    {
        ThrowIfFailing();

        if (delivery.Id == 0)
        {
            delivery.Id = _nextId++;
        }

        _deliveries.RemoveAll(stored => stored.Id == delivery.Id);
        _deliveries.Add(delivery.Clone());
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
