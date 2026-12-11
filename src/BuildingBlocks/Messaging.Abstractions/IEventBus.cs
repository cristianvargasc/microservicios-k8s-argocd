namespace CommercePlatform.Messaging;

public interface IEventBus
{
    Task PublishAsync<T>(string topic, T message, CancellationToken cancellationToken = default);

    Task SubscribeAsync<T>(
        string topic,
        string subscription,
        Func<T, CancellationToken, Task> handler,
        CancellationToken cancellationToken = default);
}
