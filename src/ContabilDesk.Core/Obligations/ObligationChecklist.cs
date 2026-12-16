using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Obligations;

public sealed record ObligationChecklist(IReadOnlyList<ObligationDelivery> Items, bool IsExample);

public sealed record ObligationChange(
    ObligationStatus Status,
    DateTime? DeliveredAt,
    string Note,
    string? ReceiptSource = null,
    bool RemovesReceipt = false);
