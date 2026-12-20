namespace BizConnect.Messaging;

/// <summary>One event-type binding of an inbox queue, including the publisher identity RabbitMQ verifies on UserId.</summary>
public sealed class RabbitMqBinding
{
    public string EventType { get; set; } = "";
    public int PayloadVersion { get; set; }
    public string ProducerService { get; set; } = "";
    // RabbitMQ validates BasicProperties.UserId against the authenticated publisher.
    // Deployment MUST prohibit the impersonator tag and enforce per-service publish ACLs.
    public string AuthenticatedUser { get; set; } = "";
}
