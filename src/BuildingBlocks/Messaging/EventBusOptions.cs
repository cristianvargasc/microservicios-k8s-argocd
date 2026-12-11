namespace CommercePlatform.Messaging;

public sealed class EventBusOptions
{
    public const string SectionName = "EventBus";

    public string Provider { get; set; } = "RabbitMQ";
    public string RabbitMqConnectionString { get; set; } = "amqp://guest:guest@localhost:5672";
    public string KafkaBootstrapServers { get; set; } = "localhost:9092";
    public string AzureServiceBusConnectionString { get; set; } = "";
    public string Exchange { get; set; } = "commerce.events";
}
