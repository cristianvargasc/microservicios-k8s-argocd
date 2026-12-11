using CommercePlatform.Contracts;
using CommercePlatform.Messaging;
using CommercePlatform.Orders.Application;

namespace CommercePlatform.Orders.Api;

internal sealed class InventoryResultConsumer(
    IEventBus eventBus,
    IServiceScopeFactory scopeFactory,
    ILogger<InventoryResultConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await eventBus.SubscribeAsync<InventoryReservationCompleted>(
                    EventTopics.InventoryReservationCompleted,
                    EventSubscriptions.OrdersInventoryResults,
                    async (result, cancellationToken) =>
                    {
                        await using var scope = scopeFactory.CreateAsyncScope();
                        var service = scope.ServiceProvider.GetRequiredService<OrderService>();
                        await service.ApplyInventoryResultAsync(result, cancellationToken);
                    },
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Order inventory-result consumer failed; retrying in five seconds.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
