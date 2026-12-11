namespace CommercePlatform.Orders.Domain;

public enum OrderStatus
{
    PendingInventory,
    Confirmed,
    Rejected
}

public sealed class Order
{
    private Order()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public OrderStatus Status { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static Order Place(Guid productId, int quantity)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("A product is required.", nameof(productId));
        }

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
        }

        return new Order
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            Quantity = quantity,
            Status = OrderStatus.PendingInventory,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public void CompleteInventoryReservation(bool reserved, string? reason)
    {
        if (Status != OrderStatus.PendingInventory)
        {
            return;
        }

        Status = reserved ? OrderStatus.Confirmed : OrderStatus.Rejected;
        RejectionReason = reserved ? null : reason ?? "Insufficient inventory.";
    }
}
