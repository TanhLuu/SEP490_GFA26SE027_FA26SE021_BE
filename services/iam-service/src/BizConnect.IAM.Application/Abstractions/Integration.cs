using System.Text.Json;

namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Versioned transport contract. Payloads contain explicit event DTOs, never EF entities or credentials.</summary>
public sealed record IntegrationEnvelope(Guid EventId, string EventType, int PayloadVersion,
    string ProducerService, string? AggregateType, Guid? AggregateId, DateTimeOffset OccurredAt,
    string CorrelationId, Guid? CausationId, JsonElement Payload);

/// <summary>A transport adapter completes only after the destination acknowledges acceptance; failure must throw.</summary>
/// <remarks>Acceptance is not consumer completion. A lost database commit can resend the same EventId.</remarks>
public interface IIntegrationEventPublisher
{
    /// <summary>True only when the adapter has usable required transport configuration; never hard-code true in a no-op adapter.</summary>
    bool IsConfigured { get; }
    Task PublishAsync(IntegrationEnvelope envelope, CancellationToken ct);
}

/// <summary>Internal adapter boundary, deliberately absent from public HTTP controllers.</summary>
/// <remarks>The adapter must authenticate the producer independently of envelope data (for example broker ACLs).
/// Never obtain authenticatedProducer from a frontend header or simply copy ProducerService into it.</remarks>
public interface IIntegrationEventReceiver
{
    /// <summary>Returns Processed/Duplicate for acknowledgement, Failed for bounded retry, or Exhausted for operator/dead-letter handling.</summary>
    Task<InboxResult> ReceiveAsync(IntegrationEnvelope envelope, string authenticatedProducer, CancellationToken ct = default);
}

/// <summary>Consumer acknowledgement outcomes; invalid/untrusted input instead throws a safe business error.</summary>
public enum InboxResult { Processed, Duplicate, Failed, Exhausted }

/// <summary>Request/consumer scoped tracing metadata; it grants no authority.</summary>
public sealed class IntegrationContext
{
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");
    public Guid? CausationId { get; set; }
    public static bool IsSafe(string? value) => value is { Length: > 0 and <= 64 }
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}

/// <summary>Explicit fixed-purpose contracts. Tenant IDs belong to Platform/Tenant; Company IDs to Company/Membership.</summary>
/// <remarks>IAM treats these as external UUIDs, with no cross-database lookup or foreign key.</remarks>
public sealed record AssociationAdminAccessGrantedV1(Guid AccountId, Guid TenantId);
/// <summary>Revokes only the named account's canonical association access at the externally owned tenant.</summary>
public sealed record AssociationAdminAccessRevokedV1(Guid AccountId, Guid TenantId);
/// <summary>Company/Membership alone may grant canonical business ownership at its external company UUID.</summary>
public sealed record BusinessOwnerAccessGrantedV1(Guid AccountId, Guid CompanyId);
/// <summary>Revokes only the named account's canonical ownership access at the specified company.</summary>
public sealed record BusinessOwnerAccessRevokedV1(Guid AccountId, Guid CompanyId);
