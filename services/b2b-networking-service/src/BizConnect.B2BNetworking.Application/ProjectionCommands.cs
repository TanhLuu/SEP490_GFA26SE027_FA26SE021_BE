using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application;

// Internal application inputs, not production event contracts or public API DTOs.
public sealed record UpsertCompanySearchProjectionCommand(IntegrationEnvelope Event, Guid CompanyId,
    string DisplayName, string? Description, string? LogoObjectKey,
    string Status, long SourceVersion, DateTimeOffset UpdatedAt) : IRequest<ProjectionResult>;

public sealed record IndustryInput(Guid IndustryId, string IndustryName);
public sealed record ReplaceCompanyIndustryProjectionCommand(IntegrationEnvelope Event, Guid CompanyId,
    IReadOnlyList<IndustryInput> Industries) : IRequest<ProjectionResult>;

public sealed record UpsertCompanyMembershipProjectionCommand(IntegrationEnvelope Event, Guid MembershipId,
    Guid TenantId, Guid CompanyId, Guid? PackageId, string Status, long SourceVersion,
    DateTimeOffset UpdatedAt) : IRequest<ProjectionResult>;

public static class ProjectionValidation
{
    public static void Require(bool condition)
    {
        if (!condition) throw new RequestFailure(400, "INVALID_PROJECTION_EVENT");
    }

    public static void Text(string? value, int max) =>
        Require(!string.IsNullOrWhiteSpace(value) && value.Length <= max);

    public static void Version(long version, DateTimeOffset updatedAt) =>
        Require(version >= 0 && updatedAt != default && updatedAt.Offset == TimeSpan.Zero);

    public static void Envelope(IntegrationEnvelope envelope)
    {
        Require(envelope.EventId != Guid.Empty && envelope.PayloadVersion > 0 &&
            envelope.OccurredAt != default && envelope.OccurredAt.Offset == TimeSpan.Zero &&
            envelope.AggregateId != Guid.Empty && (envelope.AggregateType is null || envelope.AggregateType.Length <= 100));
        Text(envelope.EventType, 150);
        Text(envelope.ProducerService, 100);
        Require(envelope.Payload.Length <= 1_048_576);
        try { using var document = JsonDocument.Parse(envelope.Payload); }
        catch (JsonException) { throw new RequestFailure(400, "INVALID_PROJECTION_EVENT"); }
    }
}

public sealed class UpsertCompanySearchProjectionHandler(IProjectionRepository repository, IIntegrationEventProcessor processor)
    : IRequestHandler<UpsertCompanySearchProjectionCommand, ProjectionResult>
{
    public Task<ProjectionResult> Handle(UpsertCompanySearchProjectionCommand request, CancellationToken cancellationToken)
    {
        ProjectionValidation.Envelope(request.Event);
        ProjectionValidation.Require(request.CompanyId != Guid.Empty &&
            request.Status is "ACTIVE" or "SUSPENDED" or "DEACTIVATED" &&
            (request.LogoObjectKey is null || request.LogoObjectKey.Length <= 500));
        ProjectionValidation.Text(request.DisplayName, 255);
        ProjectionValidation.Version(request.SourceVersion, request.UpdatedAt);
        return processor.ProcessAsync(request.Event, ct => repository.UpsertAsync(new CompanySearchProjection
        {
            CompanyId = request.CompanyId,
            DisplayName = request.DisplayName,
            Description = request.Description,
            LogoObjectKey = request.LogoObjectKey,
            Status = request.Status,
            SourceVersion = request.SourceVersion,
            UpdatedAt = request.UpdatedAt
        }, ct), cancellationToken);
    }
}

// Replaced by the owner-issued full Company snapshot, which orders Industry with Company.Version.
public sealed class ReplaceCompanyIndustryProjectionHandler : IRequestHandler<ReplaceCompanyIndustryProjectionCommand, ProjectionResult>
{
    public Task<ProjectionResult> Handle(ReplaceCompanyIndustryProjectionCommand request, CancellationToken cancellationToken) =>
        throw new RequestFailure(400, "VERSIONED_COMPANY_SNAPSHOT_REQUIRED");
}

public sealed class UpsertCompanyMembershipProjectionHandler(IProjectionRepository repository, IIntegrationEventProcessor processor)
    : IRequestHandler<UpsertCompanyMembershipProjectionCommand, ProjectionResult>
{
    public Task<ProjectionResult> Handle(UpsertCompanyMembershipProjectionCommand request, CancellationToken cancellationToken)
    {
        ProjectionValidation.Envelope(request.Event);
        ProjectionValidation.Require(request.MembershipId != Guid.Empty && request.TenantId != Guid.Empty &&
            request.CompanyId != Guid.Empty && request.PackageId != Guid.Empty);
        ProjectionValidation.Text(request.Status, 30);
        ProjectionValidation.Version(request.SourceVersion, request.UpdatedAt);
        return processor.ProcessAsync(request.Event, ct => repository.UpsertAsync(new CompanyMembershipProjection
        {
            MembershipId = request.MembershipId,
            TenantId = request.TenantId,
            CompanyId = request.CompanyId,
            PackageId = request.PackageId,
            Status = request.Status,
            SourceVersion = request.SourceVersion,
            UpdatedAt = request.UpdatedAt
        }, ct), cancellationToken);
    }
}
