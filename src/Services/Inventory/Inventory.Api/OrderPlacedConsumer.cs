using CommercePlatform.Contracts;
using CommercePlatform.Inventory.Application;
using CommercePlatform.Messaging;

namespace CommercePlatform.Inventory.Api;

internal sealed class OrderPlacedConsumer(
    IEventBus eventBus,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderPlacedConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await eventBus.SubscribeAsync<OrderPlaced>(
                    EventTopics.OrderPlaced,
                    EventSubscriptions.InventoryOrderPlaced,
                    async (order, cancellationToken) =>
                    {
                        await using var scope = scopeFactory.CreateAsyncScope();
                        var service = scope.ServiceProvider.GetRequiredService<InventoryService>();
                        await service.ProcessOrderAsync(order, cancellationToken);
                    },
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Inventory order consumer failed; retrying in five seconds.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
