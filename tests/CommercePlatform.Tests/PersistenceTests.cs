using CommercePlatform.Contracts;
using CommercePlatform.Inventory.Domain;
using CommercePlatform.Inventory.Infrastructure;
using CommercePlatform.Orders.Domain;
using CommercePlatform.Orders.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CommercePlatform.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task ReprocessingAnOrderReservesStockOnlyOnce()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(connection).Options;
        await using var database = new InventoryDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var productId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        database.Stock.Add(InventoryStock.Create(productId, "Test product", 2));
        await database.SaveChangesAsync();

        var repository = new InventoryRepository(database);
        var first = await repository.ReserveForOrderAsync(orderId, productId, 1, CancellationToken.None);
        var repeated = await repository.ReserveForOrderAsync(orderId, productId, 1, CancellationToken.None);

        Assert.True(first.Reserved);
        Assert.True(repeated.Reserved);
        Assert.Equal(1, await database.Stock.Select(stock => stock.AvailableQuantity).SingleAsync());
        Assert.Equal(1, await database.Reservations.CountAsync());
        Assert.Equal(1, await database.Outbox.CountAsync());
    }

    [Fact]
    public async Task PlacingOrderPersistsOrderAndOutboxEventTogether()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var order = Order.Place(Guid.NewGuid(), 3);
        var integrationEvent = new OrderPlaced(order.Id, order.ProductId, order.Quantity, order.CreatedAt);

        var repository = new OrderRepository(database);
        await repository.AddAsync(order, integrationEvent, CancellationToken.None);

        Assert.Equal(1, await database.Orders.CountAsync());
        Assert.Single(await repository.GetPendingEventsAsync(CancellationToken.None));
    }
}
