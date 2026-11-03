using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Projections;
using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Projections.Commands.ReplaceCompanyIndustryProjection;

public sealed record ReplaceCompanyIndustryProjectionCommand(IntegrationEnvelope Event, Guid CompanyId,
    IReadOnlyList<IndustryInput> Industries) : ICommand<ProjectionResult>;
