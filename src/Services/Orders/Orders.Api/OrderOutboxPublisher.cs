using CommercePlatform.Contracts;
using CommercePlatform.Messaging;
using CommercePlatform.Orders.Application;

namespace CommercePlatform.Orders.Api;

internal sealed class OrderOutboxPublisher(
    IEventBus eventBus,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderOutboxPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
                var pendingEvents = await repository.GetPendingEventsAsync(stoppingToken);
                foreach (var pending in pendingEvents)
                {
                    await eventBus.PublishAsync(EventTopics.OrderPlaced, pending.Event, stoppingToken);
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
                logger.LogError(exception, "Order outbox dispatch failed; pending messages will be retried.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
