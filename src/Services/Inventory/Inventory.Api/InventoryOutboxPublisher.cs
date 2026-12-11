using CommercePlatform.Contracts;
using CommercePlatform.Inventory.Application;
using CommercePlatform.Messaging;

namespace CommercePlatform.Inventory.Api;

internal sealed class InventoryOutboxPublisher(
    IEventBus eventBus,
    IServiceScopeFactory scopeFactory,
    ILogger<InventoryOutboxPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IInventoryRepository>();
                var pendingEvents = await repository.GetPendingEventsAsync(stoppingToken);
                foreach (var pending in pendingEvents)
                {
                    await eventBus.PublishAsync(EventTopics.InventoryReservationCompleted, pending.Event, stoppingToken);
                    await repository.MarkEventPublishedAsync(pending.Id, stoppingToken);
                }

                await Task.Delay(
                    pendingEvents.Count == 0 ? TimeSpan.FromSeconds(2) : TimeSpan.FromMilliseconds(100),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Inventory outbox dispatch failed; pending messages will be retried.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
