namespace BizConnect.IAM.Infrastructure.Integration;

/// <summary>Bounded dispatch and ingress budgets. Disabled messaging intentionally accumulates pending events.</summary>
public sealed class MessagingOptions
{
    public bool Enabled { get; set; }
    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);
    public int BatchSize { get; set; } = 20;
    public int MaxRetryCount { get; set; } = 5;
    public TimeSpan BaseRetryDelay { get; set; } = TimeSpan.FromSeconds(10);
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan PublishTimeout { get; set; } = TimeSpan.FromSeconds(10);
    public int MaxPayloadBytes { get; set; } = 65536;
    public bool IsValid() => PollingInterval >= TimeSpan.FromMilliseconds(100) && PollingInterval <= TimeSpan.FromHours(1)
        && BatchSize is >= 1 and <= 100 && MaxRetryCount is >= 1 and <= 20
        && BaseRetryDelay >= TimeSpan.FromSeconds(1) && MaxRetryDelay >= BaseRetryDelay && MaxRetryDelay <= TimeSpan.FromDays(1)
        && PublishTimeout >= TimeSpan.FromSeconds(1) && PublishTimeout <= TimeSpan.FromMinutes(1)
        && MaxPayloadBytes is >= 1024 and <= 1048576;
    public TimeSpan RetryDelay(int attempts) => TimeSpan.FromSeconds(Math.Min(MaxRetryDelay.TotalSeconds,
        BaseRetryDelay.TotalSeconds * Math.Pow(2, Math.Clamp(attempts - 1, 0, 20))));
}
