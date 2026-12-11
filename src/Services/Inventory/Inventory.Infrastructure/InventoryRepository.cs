using CommercePlatform.Inventory.Application;
using CommercePlatform.Inventory.Domain;
using CommercePlatform.Contracts;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CommercePlatform.Inventory.Infrastructure;

public sealed class InventoryRepository(InventoryDbContext db) : IInventoryRepository
{
    public async Task<IReadOnlyList<InventoryStock>> GetStockAsync(CancellationToken cancellationToken) =>
        await db.Stock.AsNoTracking().OrderBy(stock => stock.Name).ToListAsync(cancellationToken);

    public async Task<InventoryReservation> ReserveForOrderAsync(
        Guid orderId,
        Guid productId,
        int quantity,
        CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty || productId == Guid.Empty || quantity <= 0)
        {
            throw new ArgumentException("A valid order, product, and positive quantity are required.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.Reservations.SingleOrDefaultAsync(
            reservation => reservation.OrderId == orderId,
            cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var stock = await db.Stock.SingleOrDefaultAsync(
            item => item.ProductId == productId,
            cancellationToken);
        var reserved = stock?.TryReserve(quantity) ?? false;
        var reservation = InventoryReservation.Complete(
            orderId,
            productId,
            quantity,
            reserved,
            stock is null ? "Product not found." : reserved ? null : "Insufficient inventory.");
        await db.Reservations.AddAsync(reservation, cancellationToken);
        await db.Outbox.AddAsync(
            OutboxMessage.Create(
                EventTopics.InventoryReservationCompleted,
                new InventoryReservationCompleted(
                    reservation.OrderId,
                    reservation.ProductId,
                    reservation.Quantity,
                    reservation.Reserved,
                    reservation.Reason,
                    reservation.OccurredAt)),
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return reservation;
    }

    public async Task<IReadOnlyList<PendingInventoryEvent>> GetPendingEventsAsync(CancellationToken cancellationToken)
    {
        var pending = await db.Outbox
            .AsNoTracking()
            .Where(message => message.PublishedAt == null)
            .OrderBy(message => message.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        return pending.Select(message => new PendingInventoryEvent(
            message.Id,
            JsonSerializer.Deserialize<InventoryReservationCompleted>(message.Payload)
                ?? throw new InvalidOperationException($"Outbox event {message.Id} is invalid."))).ToList();
    }

    public async Task MarkEventPublishedAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var message = await db.Outbox.SingleAsync(item => item.Id == eventId, cancellationToken);
        message.MarkPublished();
        await db.SaveChangesAsync(cancellationToken);
    }
}
