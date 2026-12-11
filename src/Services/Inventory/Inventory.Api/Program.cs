using CommercePlatform.Inventory.Api;
using CommercePlatform.Inventory.Application;
using CommercePlatform.Inventory.Infrastructure;
using CommercePlatform.Messaging;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEventBus(builder.Configuration);
builder.Services.AddInventoryPersistence(builder.Configuration);
builder.Services.AddScoped<InventoryService>();
builder.Services.AddHostedService<OrderPlacedConsumer>();
builder.Services.AddHostedService<InventoryOutboxPublisher>();

var app = builder.Build();

await app.Services.InitializeInventoryAsync();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapGet("/health/ready", async (InventoryDbContext database, CancellationToken cancellationToken) =>
    await database.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
app.MapGet("/inventory", async (InventoryService service, CancellationToken cancellationToken) =>
    Results.Ok(await service.GetStockAsync(cancellationToken)));

app.Run();
