using CommercePlatform.Contracts;
using CommercePlatform.Orders.Domain;

namespace CommercePlatform.Orders.Application;

public sealed class OrderService(IOrderRepository orders)
{
    public async Task<Order> PlaceAsync(Guid productId, int quantity, CancellationToken cancellationToken)
    {
        var order = Order.Place(productId, quantity);
        var integrationEvent = new OrderPlaced(order.Id, order.ProductId, order.Quantity, order.CreatedAt);
        await orders.AddAsync(order, integrationEvent, cancellationToken);
        return order;
    }

    public async Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await orders.GetByIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken cancellationToken) =>
        orders.GetAllAsync(cancellationToken);

    public async Task ApplyInventoryResultAsync(
        InventoryReservationCompleted result,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(result.OrderId, cancellationToken);
        if (order is null)
        {
            return;
        }

        order.CompleteInventoryReservation(result.Reserved, result.Reason);
        await orders.SaveChangesAsync(cancellationToken);
    }
}
