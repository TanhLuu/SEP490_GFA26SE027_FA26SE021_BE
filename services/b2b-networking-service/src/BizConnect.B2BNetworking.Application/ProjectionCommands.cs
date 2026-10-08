using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application;

// Internal application inputs, not production event contracts or public API DTOs.
public sealed record UpsertCompanySearchProjectionCommand(IntegrationEnvelope Event, Guid CompanyId,
    string DisplayName, string? Description, string? LogoObjectKey, string ProfileVisibility,
    string Status, long SourceVersion, DateTimeOffset UpdatedAt) : IRequest<ProjectionResult>;

public sealed record IndustryInput(Guid IndustryId, string IndustryName, bool IsPrimary);
public sealed record ReplaceCompanyIndustryProjectionCommand(IntegrationEnvelope Event, Guid CompanyId,
    IReadOnlyList<IndustryInput> Industries) : IRequest<ProjectionResult>;

public sealed record UpsertCompanyCapabilityProjectionCommand(IntegrationEnvelope Event, Guid CapabilityId,
    Guid CompanyId, string Name, string Description, string VisibilityLevel, string Status,
    long SourceVersion, DateTimeOffset UpdatedAt) : IRequest<ProjectionResult>;

public sealed record UpsertCompanyMembershipProjectionCommand(IntegrationEnvelope Event, Guid MembershipId,
    Guid TenantId, Guid CompanyId, Guid? TierId, string Status, long SourceVersion,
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
        ProjectionValidation.Text(request.ProfileVisibility, 40);
        ProjectionValidation.Version(request.SourceVersion, request.UpdatedAt);
        return processor.ProcessAsync(request.Event, ct => repository.UpsertAsync(new CompanySearchProjection
        {
            CompanyId = request.CompanyId,
            DisplayName = request.DisplayName,
            Description = request.Description,
            LogoObjectKey = request.LogoObjectKey,
            ProfileVisibility = request.ProfileVisibility,
            Status = request.Status,
            SourceVersion = request.SourceVersion,
            UpdatedAt = request.UpdatedAt
        }, ct), cancellationToken);
    }
}

public sealed class ReplaceCompanyIndustryProjectionHandler(IProjectionRepository repository, IIntegrationEventProcessor processor)
    : IRequestHandler<ReplaceCompanyIndustryProjectionCommand, ProjectionResult>
{
    public Task<ProjectionResult> Handle(ReplaceCompanyIndustryProjectionCommand request, CancellationToken cancellationToken)
    {
        ProjectionValidation.Envelope(request.Event);
        ProjectionValidation.Require(request.CompanyId != Guid.Empty && request.Industries.Count <= 100 &&
            request.Industries.Select(x => x.IndustryId).Distinct().Count() == request.Industries.Count);
        foreach (var industry in request.Industries)
        {
            ProjectionValidation.Require(industry.IndustryId != Guid.Empty);
            ProjectionValidation.Text(industry.IndustryName, 200);
        }
        var industries = request.Industries.Select(x => new CompanyIndustryProjection
        {
            CompanyId = request.CompanyId,
            IndustryId = x.IndustryId,
            IndustryName = x.IndustryName,
            IsPrimary = x.IsPrimary
        }).ToArray();
        return processor.ProcessAsync(request.Event,
            ct => repository.ReplaceIndustriesAsync(request.CompanyId, industries, ct), cancellationToken);
    }
}

public sealed class UpsertCompanyCapabilityProjectionHandler(IProjectionRepository repository, IIntegrationEventProcessor processor)
    : IRequestHandler<UpsertCompanyCapabilityProjectionCommand, ProjectionResult>
{
    public Task<ProjectionResult> Handle(UpsertCompanyCapabilityProjectionCommand request, CancellationToken cancellationToken)
    {
        ProjectionValidation.Envelope(request.Event);
        ProjectionValidation.Require(request.CapabilityId != Guid.Empty && request.CompanyId != Guid.Empty &&
            request.Status is "ACTIVE" or "ARCHIVED");
        ProjectionValidation.Text(request.Name, 200);
        ProjectionValidation.Text(request.Description, int.MaxValue);
        ProjectionValidation.Text(request.VisibilityLevel, 40);
        ProjectionValidation.Version(request.SourceVersion, request.UpdatedAt);
        // No private capability contents are persisted without a producer grant.
        // A newer redaction marker prevents stale public events resurrecting data.
        var allowed = request.VisibilityLevel is "PUBLIC" or "MEMBERS_ONLY";
        return processor.ProcessAsync(request.Event, ct => repository.UpsertAsync(new CompanyCapabilityProjection
        {
            CapabilityId = request.CapabilityId,
            CompanyId = request.CompanyId,
            Name = allowed ? request.Name : "[redacted]",
            Description = allowed ? request.Description : "",
            VisibilityLevel = request.VisibilityLevel,
            Status = allowed ? request.Status : "ARCHIVED",
            SourceVersion = request.SourceVersion,
            UpdatedAt = request.UpdatedAt
        }, ct), cancellationToken);
    }
}

public sealed class UpsertCompanyMembershipProjectionHandler(IProjectionRepository repository, IIntegrationEventProcessor processor)
    : IRequestHandler<UpsertCompanyMembershipProjectionCommand, ProjectionResult>
{
    public Task<ProjectionResult> Handle(UpsertCompanyMembershipProjectionCommand request, CancellationToken cancellationToken)
    {
        ProjectionValidation.Envelope(request.Event);
        ProjectionValidation.Require(request.MembershipId != Guid.Empty && request.TenantId != Guid.Empty &&
            request.CompanyId != Guid.Empty && request.TierId != Guid.Empty);
        ProjectionValidation.Text(request.Status, 30);
        ProjectionValidation.Version(request.SourceVersion, request.UpdatedAt);
        return processor.ProcessAsync(request.Event, ct => repository.UpsertAsync(new CompanyMembershipProjection
        {
            MembershipId = request.MembershipId,
            TenantId = request.TenantId,
            CompanyId = request.CompanyId,
            TierId = request.TierId,
            Status = request.Status,
            SourceVersion = request.SourceVersion,
            UpdatedAt = request.UpdatedAt
        }, ct), cancellationToken);
    }
}
