namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class IamTransportOptions
{
    public const string SectionName = "PlatformIntegration";

    public string Address { get; init; } = string.Empty;

    public int TimeoutSeconds { get; init; } = 10;
}

public sealed class OutboxProcessorOptions
{
    public const int LeaseSafetyMarginSeconds = 5;
    public int LeaseSeconds { get; init; } = 30;
    public const string SectionName = "OutboxProcessor";

    public bool Enabled { get; init; }

    public int BatchSize { get; init; } = 20;

    public int PollingDelaySeconds { get; init; } = 10;

    public int MaxRetryCount { get; init; } = 8;

    public int BaseRetryDelaySeconds { get; init; } = 5;

    public int MaxRetryDelaySeconds { get; init; } = 900;
}
