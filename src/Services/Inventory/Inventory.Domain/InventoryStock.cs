namespace CommercePlatform.Inventory.Domain;

public sealed class InventoryStock
{
    private InventoryStock()
    {
    }

    public Guid ProductId { get; private set; }
    public string Name { get; private set; } = "";
    public int AvailableQuantity { get; private set; }

    public static InventoryStock Create(Guid productId, string name, int quantity)
    {
        if (productId == Guid.Empty || string.IsNullOrWhiteSpace(name) || quantity < 0)
        {
            throw new ArgumentException("Product id, name, and a non-negative quantity are required.");
        }

        return new InventoryStock { ProductId = productId, Name = name, AvailableQuantity = quantity };
    }

    public bool TryReserve(int quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
        }

        if (AvailableQuantity < quantity)
        {
            return false;
        }

        AvailableQuantity -= quantity;
        return true;
    }
}
