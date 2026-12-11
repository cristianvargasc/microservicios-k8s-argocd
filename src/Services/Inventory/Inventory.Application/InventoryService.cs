using CommercePlatform.Contracts;
using CommercePlatform.Inventory.Domain;

namespace CommercePlatform.Inventory.Application;

public sealed class InventoryService(IInventoryRepository inventory)
{
    public Task<IReadOnlyList<InventoryStock>> GetStockAsync(CancellationToken cancellationToken) =>
        inventory.GetStockAsync(cancellationToken);

    public async Task ProcessOrderAsync(OrderPlaced order, CancellationToken cancellationToken)
    {
        await inventory.ReserveForOrderAsync(
            order.OrderId,
            order.ProductId,
            order.Quantity,
            cancellationToken);
    }
}
