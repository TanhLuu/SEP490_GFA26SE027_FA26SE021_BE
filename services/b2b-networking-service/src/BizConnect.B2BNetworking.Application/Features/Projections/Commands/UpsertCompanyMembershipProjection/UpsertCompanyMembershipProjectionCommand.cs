using BizConnect.B2BNetworking.Application.Common;
using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Projections.Commands.UpsertCompanyMembershipProjection;

public sealed record UpsertCompanyMembershipProjectionCommand(IntegrationEnvelope Event, Guid MembershipId,
    Guid TenantId, Guid CompanyId, Guid? PackageId, string Status, long SourceVersion,
    DateTimeOffset UpdatedAt) : ICommand<ProjectionResult>;
