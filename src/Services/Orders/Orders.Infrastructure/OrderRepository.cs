using System.Text.Json;
using CommercePlatform.Contracts;
using CommercePlatform.Orders.Application;
using CommercePlatform.Orders.Domain;
using Microsoft.EntityFrameworkCore;

namespace CommercePlatform.Orders.Infrastructure;

public sealed class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public async Task AddAsync(Order order, OrderPlaced integrationEvent, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Orders.AddAsync(order, cancellationToken);
        await db.Outbox.AddAsync(
            OutboxMessage.Create(EventTopics.OrderPlaced, integrationEvent),
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Orders.SingleOrDefaultAsync(order => order.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking().OrderByDescending(order => order.CreatedAt).ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<IReadOnlyList<PendingOrderEvent>> GetPendingEventsAsync(CancellationToken cancellationToken)
    {
        var pending = await db.Outbox
            .AsNoTracking()
            .Where(message => message.PublishedAt == null)
            .OrderBy(message => message.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        return pending.Select(message => new PendingOrderEvent(
            message.Id,
            JsonSerializer.Deserialize<OrderPlaced>(message.Payload)
                ?? throw new InvalidOperationException($"Outbox event {message.Id} is invalid."))).ToList();
    }

    public async Task MarkEventPublishedAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var message = await db.Outbox.SingleAsync(item => item.Id == eventId, cancellationToken);
        message.MarkPublished();
        await db.SaveChangesAsync(cancellationToken);
    }
}
