namespace CommercePlatform.Inventory.Domain;

public sealed class InventoryReservation
{
    private InventoryReservation()
    {
    }

    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public bool Reserved { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }

    public static InventoryReservation Complete(
        Guid orderId,
        Guid productId,
        int quantity,
        bool reserved,
        string? reason) =>
        new()
        {
            OrderId = orderId,
            ProductId = productId,
            Quantity = quantity,
            Reserved = reserved,
            Reason = reserved ? null : reason,
            OccurredAt = DateTimeOffset.UtcNow
        };
}
