using Azure.Messaging.ServiceBus;
using CommercePlatform.Contracts;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CommercePlatform.Messaging;

public static class EventBusRegistration
{
    public static IServiceCollection AddEventBus(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EventBusOptions>(configuration.GetSection(EventBusOptions.SectionName));
        var provider = configuration[$"{EventBusOptions.SectionName}:Provider"] ?? "RabbitMQ";

        switch (provider.Trim().ToLowerInvariant())
        {
            case "rabbitmq":
                services.AddSingleton<IEventBus, RabbitMqEventBus>();
                break;
            case "kafka":
                services.AddSingleton<IEventBus, KafkaEventBus>();
                break;
            case "azureservicebus":
                services.AddSingleton<IEventBus, AzureServiceBusEventBus>();
                break;
            default:
                throw new InvalidOperationException(
                    $"Unsupported EventBus:Provider '{provider}'. Use RabbitMQ, Kafka, or AzureServiceBus.");
        }

        return services;
    }

    private sealed class RabbitMqEventBus(
        IOptions<EventBusOptions> options,
        ILogger<RabbitMqEventBus> logger) : IEventBus, IAsyncDisposable
    {
        private readonly ConnectionFactory _factory = new()
        {
            Uri = new Uri(options.Value.RabbitMqConnectionString),
            AutomaticRecoveryEnabled = true
        };
        private readonly SemaphoreSlim _connectionLock = new(1, 1);
        private IConnection? _connection;

        public async Task PublishAsync<T>(string topic, T message, CancellationToken cancellationToken = default)
        {
            var connection = await GetConnectionAsync(cancellationToken);
            await using var channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                cancellationToken);
            var subscription = topic switch
            {
                EventTopics.OrderPlaced => EventSubscriptions.InventoryOrderPlaced,
                EventTopics.InventoryReservationCompleted => EventSubscriptions.OrdersInventoryResults,
                _ => throw new InvalidOperationException($"No RabbitMQ subscription is configured for event topic '{topic}'.")
            };
            await EnsureSubscriptionTopologyAsync(channel, topic, subscription, cancellationToken);
            var body = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message);
            await channel.BasicPublishAsync(
                options.Value.Exchange,
                topic,
                mandatory: true,
                new BasicProperties { ContentType = "application/json", DeliveryMode = DeliveryModes.Persistent },
                body,
                cancellationToken);
        }

        public async Task SubscribeAsync<T>(
            string topic,
            string subscription,
            Func<T, CancellationToken, Task> handler,
            CancellationToken cancellationToken = default)
        {
            var connection = await GetConnectionAsync(cancellationToken);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            await EnsureSubscriptionTopologyAsync(channel, topic, subscription, cancellationToken);
            await channel.BasicQosAsync(0, 1, global: false, cancellationToken: cancellationToken);

            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += async (_, delivery) =>
            {
                try
                {
                    var message = System.Text.Json.JsonSerializer.Deserialize<T>(delivery.Body.Span)
                        ?? throw new InvalidOperationException($"Message on '{topic}' could not be deserialized as {typeof(T).Name}.");
                    await handler(message, cancellationToken);
                    await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    logger.LogError(exception, "Failed to process {Topic}; sending message to the dead-letter queue.", topic);
                    await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);
                }
            };

            await channel.BasicConsumeAsync(subscription, autoAck: false, consumer, cancellationToken);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            await _connectionLock.WaitAsync(cancellationToken);
            try
            {
                if (_connection is not { IsOpen: true })
                {
                    _connection = await _factory.CreateConnectionAsync(cancellationToken);
                }

                return _connection;
            }
            finally
            {
                _connectionLock.Release();
            }
        }

        private async Task EnsureSubscriptionTopologyAsync(
            IChannel channel,
            string topic,
            string subscription,
            CancellationToken cancellationToken)
        {
            var deadLetterExchange = $"{options.Value.Exchange}.dead";
            await channel.ExchangeDeclareAsync(options.Value.Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
            await channel.ExchangeDeclareAsync(deadLetterExchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
            await channel.QueueDeclareAsync(
                subscription,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: new Dictionary<string, object?>
                {
                    ["x-dead-letter-exchange"] = deadLetterExchange,
                    ["x-dead-letter-routing-key"] = topic
                },
                cancellationToken: cancellationToken);
            await channel.QueueDeclareAsync($"{subscription}.dead", durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
            await channel.QueueBindAsync(subscription, options.Value.Exchange, topic, cancellationToken: cancellationToken);
            await channel.QueueBindAsync($"{subscription}.dead", deadLetterExchange, topic, cancellationToken: cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
            }

            _connectionLock.Dispose();
        }
    }

    private sealed class KafkaEventBus(
        IOptions<EventBusOptions> options,
        ILogger<KafkaEventBus> logger) : IEventBus
    {
        public async Task PublishAsync<T>(string topic, T message, CancellationToken cancellationToken = default)
        {
            var config = new ProducerConfig { BootstrapServers = options.Value.KafkaBootstrapServers };
            using var producer = new ProducerBuilder<string, string>(config).Build();
            var payload = System.Text.Json.JsonSerializer.Serialize(message);
            await producer.ProduceAsync(topic, new Message<string, string>
            {
                Key = Guid.NewGuid().ToString(),
                Value = payload
            }, cancellationToken);
        }

        public async Task SubscribeAsync<T>(
            string topic,
            string subscription,
            Func<T, CancellationToken, Task> handler,
            CancellationToken cancellationToken = default)
        {
            var config = new ConsumerConfig
            {
                BootstrapServers = options.Value.KafkaBootstrapServers,
                GroupId = subscription,
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = false
            };
            using var consumer = new ConsumerBuilder<string, string>(config).Build();
            consumer.Subscribe(topic);

            while (!cancellationToken.IsCancellationRequested)
            {
                ConsumeResult<string, string> result;
                try
                {
                    result = consumer.Consume(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                var message = System.Text.Json.JsonSerializer.Deserialize<T>(result.Message.Value)
                    ?? throw new InvalidOperationException($"Message on '{topic}' could not be deserialized as {typeof(T).Name}.");
                await handler(message, cancellationToken);
                consumer.Commit(result);
                logger.LogDebug("Committed {Topic} offset {Offset}.", topic, result.Offset);
            }
        }
    }

    private sealed class AzureServiceBusEventBus(
        IOptions<EventBusOptions> options,
        ILogger<AzureServiceBusEventBus> logger) : IEventBus, IAsyncDisposable
    {
        private readonly ServiceBusClient _client = CreateClient(options.Value);

        public async Task PublishAsync<T>(string topic, T message, CancellationToken cancellationToken = default)
        {
            await using var sender = _client.CreateSender(topic);
            var body = System.Text.Json.JsonSerializer.Serialize(message);
            await sender.SendMessageAsync(new ServiceBusMessage(body) { ContentType = "application/json" }, cancellationToken);
        }

        public async Task SubscribeAsync<T>(
            string topic,
            string subscription,
            Func<T, CancellationToken, Task> handler,
            CancellationToken cancellationToken = default)
        {
            var processor = _client.CreateProcessor(topic, subscription, new ServiceBusProcessorOptions
            {
                AutoCompleteMessages = false,
                MaxConcurrentCalls = 1
            });
            processor.ProcessMessageAsync += async args =>
            {
                try
                {
                    var message = System.Text.Json.JsonSerializer.Deserialize<T>(args.Message.Body)
                        ?? throw new InvalidOperationException($"Message on '{topic}' could not be deserialized as {typeof(T).Name}.");
                    await handler(message, args.CancellationToken);
                    await args.CompleteMessageAsync(args.Message, args.CancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !args.CancellationToken.IsCancellationRequested)
                {
                    logger.LogError(exception, "Failed to process {Topic}; abandoning message.", topic);
                    await args.AbandonMessageAsync(args.Message, cancellationToken: args.CancellationToken);
                }
            };
            processor.ProcessErrorAsync += args =>
            {
                logger.LogError(args.Exception, "Azure Service Bus processor failed for {EntityPath}.", args.EntityPath);
                return Task.CompletedTask;
            };

            await processor.StartProcessingAsync(cancellationToken);
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            finally
            {
                await processor.StopProcessingAsync(CancellationToken.None);
                await processor.DisposeAsync();
            }
        }

        private static ServiceBusClient CreateClient(EventBusOptions options)
        {
            if (string.IsNullOrWhiteSpace(options.AzureServiceBusConnectionString))
            {
                throw new InvalidOperationException(
                    "EventBus:AzureServiceBusConnectionString is required when EventBus:Provider is AzureServiceBus.");
            }

            return new ServiceBusClient(options.AzureServiceBusConnectionString);
        }

        public ValueTask DisposeAsync() => _client.DisposeAsync();
    }
}
