using CommercePlatform.Inventory.Domain;
using CommercePlatform.Orders.Domain;

namespace CommercePlatform.Tests;

public sealed class DomainTests
{
    [Fact]
    public void OrderRequiresPositiveQuantity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Order.Place(Guid.NewGuid(), 0));
    }

    [Fact]
    public void OrderStatusChangesOnlyOnce()
    {
        var order = Order.Place(Guid.NewGuid(), 1);

        order.CompleteInventoryReservation(reserved: false, "Not available");
        order.CompleteInventoryReservation(reserved: true, reason: null);

        Assert.Equal(OrderStatus.Rejected, order.Status);
        Assert.Equal("Not available", order.RejectionReason);
    }

    [Fact]
    public void StockCannotBeOverReserved()
    {
        var stock = InventoryStock.Create(Guid.NewGuid(), "Demo item", 2);

        Assert.False(stock.TryReserve(3));
        Assert.Equal(2, stock.AvailableQuantity);
        Assert.True(stock.TryReserve(2));
        Assert.Equal(0, stock.AvailableQuantity);
    }
}
