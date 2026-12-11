using CommercePlatform.Contracts;
using CommercePlatform.Orders.Domain;

namespace CommercePlatform.Orders.Application;

public interface IOrderRepository
{
    Task AddAsync(Order order, OrderPlaced integrationEvent, CancellationToken cancellationToken);
    Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PendingOrderEvent>> GetPendingEventsAsync(CancellationToken cancellationToken);
    Task MarkEventPublishedAsync(Guid eventId, CancellationToken cancellationToken);
}

public sealed record PendingOrderEvent(Guid Id, OrderPlaced Event);
