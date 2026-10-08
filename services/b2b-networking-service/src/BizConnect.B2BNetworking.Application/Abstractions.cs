using BizConnect.B2BNetworking.Domain;

namespace BizConnect.B2BNetworking.Application;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

// Values must originate in a validated authentication/authorization contract.
public interface ICurrentActor
{
    Guid? AccountId { get; }
    string? Role { get; }
    string? ScopeType { get; }
    Guid? TenantId { get; }
    Guid? CompanyId { get; }
    IReadOnlySet<string> Permissions { get; }
}

public sealed class RequestFailure(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

public sealed record IntegrationEnvelope(Guid EventId, string EventType, string ProducerService,
    string? AggregateType, Guid? AggregateId, int PayloadVersion, string Payload, DateTimeOffset OccurredAt);

public enum ProjectionResult { Processed, Duplicate }

public interface IIntegrationEventProcessor
{
    Task<ProjectionResult> ProcessAsync(IntegrationEnvelope envelope,
        Func<CancellationToken, Task> mutation, CancellationToken cancellationToken);
}

public interface IProjectionRepository
{
    Task UpsertAsync(CompanySearchProjection projection, CancellationToken cancellationToken);
    Task UpsertAsync(CompanyCapabilityProjection projection, CancellationToken cancellationToken);
    Task UpsertAsync(CompanyMembershipProjection projection, CancellationToken cancellationToken);
    Task ReplaceIndustriesAsync(Guid companyId, IReadOnlyList<CompanyIndustryProjection> industries,
        CancellationToken cancellationToken);
}

public interface IOutboxRepository
{
    Task AddAsync(OutboxMessage message, CancellationToken cancellationToken);
    Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(int limit, CancellationToken cancellationToken);
    Task MarkPublishedAsync(Guid eventId, CancellationToken cancellationToken);
    Task MarkFailedAsync(Guid eventId, CancellationToken cancellationToken);
}

// No publisher implementation is registered without an authoritative transport.
public interface IOutboxPublisher
{
    Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken);
}
