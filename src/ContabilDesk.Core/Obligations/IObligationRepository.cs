using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Obligations;

public interface IObligationRepository
{
    Task<IReadOnlyList<ObligationDelivery>> ListAsync(int periodId);

    Task SaveAsync(ObligationDelivery delivery);
}
