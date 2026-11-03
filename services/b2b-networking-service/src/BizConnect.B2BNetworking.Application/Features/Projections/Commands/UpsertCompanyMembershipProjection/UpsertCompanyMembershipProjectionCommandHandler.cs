using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Projections;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Projections.Commands.UpsertCompanyMembershipProjection;

public sealed class UpsertCompanyMembershipProjectionCommandHandler(IProjectionStore repository, IIntegrationEventProcessor processor)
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
