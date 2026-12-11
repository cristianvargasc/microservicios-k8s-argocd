namespace CommercePlatform.Contracts;

public static class EventTopics
{
    public const string OrderPlaced = "commerce.order-placed";
    public const string InventoryReservationCompleted = "commerce.inventory-reservation-completed";
}

public static class EventSubscriptions
{
    public const string InventoryOrderPlaced = "inventory.order-placed";
    public const string OrdersInventoryResults = "orders.inventory-results";
}

public sealed record OrderPlaced(Guid OrderId, Guid ProductId, int Quantity, DateTimeOffset OccurredAt);

public sealed record InventoryReservationCompleted(
    Guid OrderId,
    Guid ProductId,
    int Quantity,
    bool Reserved,
    string? Reason,
    DateTimeOffset OccurredAt);
