using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RestoreNeedRecommendation;

public sealed record RestoreNeedRecommendationCommand(Guid CompanyId, Guid BusinessNeedId, Guid RecommendedCompanyId) : ICommand<Unit>;
