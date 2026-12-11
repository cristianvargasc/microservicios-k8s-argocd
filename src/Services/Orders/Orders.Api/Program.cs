using CommercePlatform.Messaging;
using CommercePlatform.Orders.Api;
using CommercePlatform.Orders.Application;
using CommercePlatform.Orders.Infrastructure;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEventBus(builder.Configuration);
builder.Services.AddOrdersPersistence(builder.Configuration);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddScoped<OrderService>();
builder.Services.AddHostedService<InventoryResultConsumer>();
builder.Services.AddHostedService<OrderOutboxPublisher>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
    await database.Database.EnsureCreatedAsync();
}

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapGet("/health/ready", async (OrdersDbContext database, CancellationToken cancellationToken) =>
    await database.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.MapPost("/orders", async (
    PlaceOrderRequest request,
    OrderService service,
    CancellationToken cancellationToken) =>
{
    if (request.ProductId == Guid.Empty || request.Quantity <= 0)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["request"] = ["ProductId must be valid and Quantity must be greater than zero."]
        });
    }

    var order = await service.PlaceAsync(request.ProductId, request.Quantity, cancellationToken);
    return Results.Accepted($"/orders/{order.Id}", order);
});

app.MapGet("/orders/{id:guid}", async (
    Guid id,
    OrderService service,
    CancellationToken cancellationToken) =>
{
    var order = await service.GetAsync(id, cancellationToken);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

app.MapGet("/orders", async (OrderService service, CancellationToken cancellationToken) =>
    Results.Ok(await service.GetAllAsync(cancellationToken)));

app.Run();

public sealed record PlaceOrderRequest(Guid ProductId, int Quantity);
