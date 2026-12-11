using CommercePlatform.Inventory.Domain;
using CommercePlatform.Contracts;

namespace CommercePlatform.Inventory.Application;

public interface IInventoryRepository
{
    Task<IReadOnlyList<InventoryStock>> GetStockAsync(CancellationToken cancellationToken);
    Task<InventoryReservation> ReserveForOrderAsync(
        Guid orderId,
        Guid productId,
        int quantity,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<PendingInventoryEvent>> GetPendingEventsAsync(CancellationToken cancellationToken);
    Task MarkEventPublishedAsync(Guid eventId, CancellationToken cancellationToken);
}

public sealed record PendingInventoryEvent(Guid Id, InventoryReservationCompleted Event);
