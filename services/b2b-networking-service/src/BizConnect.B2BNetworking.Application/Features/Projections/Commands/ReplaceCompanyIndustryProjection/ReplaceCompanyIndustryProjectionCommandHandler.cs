using BizConnect.B2BNetworking.Application.Common;
using System.Text.Json;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Projections.Commands.ReplaceCompanyIndustryProjection;

// Replaced by the owner-issued full Company snapshot, which orders Industry with Company.Version.
public sealed class ReplaceCompanyIndustryProjectionCommandHandler : IRequestHandler<ReplaceCompanyIndustryProjectionCommand, ProjectionResult>
{
    public Task<ProjectionResult> Handle(ReplaceCompanyIndustryProjectionCommand request, CancellationToken cancellationToken) =>
        throw new RequestFailure(400, "VERSIONED_COMPANY_SNAPSHOT_REQUIRED");
}
