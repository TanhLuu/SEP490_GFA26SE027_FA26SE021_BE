namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Request scoped tracing metadata stamped on outbox events; it grants no authority.</summary>
public sealed class IntegrationContext
{
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");
    public Guid? CausationId { get; set; }
    public static bool IsSafe(string? value) => value is { Length: > 0 and <= 64 }
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
