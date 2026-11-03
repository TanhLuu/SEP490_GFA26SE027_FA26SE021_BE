using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Projections;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Projections.Commands.UpsertCompanySearchProjection;

public sealed class UpsertCompanySearchProjectionCommandHandler(IProjectionStore repository, IIntegrationEventProcessor processor)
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
