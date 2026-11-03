using MediatR;
using Microsoft.Extensions.Logging;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Matching.Commands.GenerateNeedRecommendations;

public sealed record GenerateNeedRecommendationsCommand(Guid CompanyId, Guid BusinessNeedId, Guid TenantId, int? TopK = null) : ICommand<RecommendationsView>;
