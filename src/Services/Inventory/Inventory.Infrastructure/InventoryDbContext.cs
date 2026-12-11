using CommercePlatform.Inventory.Domain;
using Microsoft.EntityFrameworkCore;

namespace CommercePlatform.Inventory.Infrastructure;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<InventoryStock> Stock => Set<InventoryStock>();
    public DbSet<InventoryReservation> Reservations => Set<InventoryReservation>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InventoryStock>(entity =>
        {
            entity.HasKey(stock => stock.ProductId);
            entity.Property(stock => stock.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<InventoryReservation>(entity =>
        {
            entity.HasKey(reservation => reservation.OrderId);
            entity.Property(reservation => reservation.Reason).HasMaxLength(500);
        });
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(message => message.Id);
            entity.HasIndex(message => message.PublishedAt);
            entity.Property(message => message.EventType).HasMaxLength(200);
            entity.Property(message => message.CreatedAt).HasConversion(
                value => value.ToUnixTimeMilliseconds(),
                value => DateTimeOffset.FromUnixTimeMilliseconds(value));
        });
    }
}
