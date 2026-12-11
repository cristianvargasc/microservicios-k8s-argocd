using CommercePlatform.Inventory.Application;
using CommercePlatform.Inventory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CommercePlatform.Inventory.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Inventory") ?? "Data Source=inventory.db";
        services.AddDbContext<InventoryDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<IInventoryRepository, InventoryRepository>();
        return services;
    }

    public static async Task InitializeInventoryAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await db.Database.EnsureCreatedAsync(cancellationToken);

        if (!await db.Stock.AnyAsync(cancellationToken))
        {
            db.Stock.Add(InventoryStock.Create(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                "Sample product",
                100));
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
