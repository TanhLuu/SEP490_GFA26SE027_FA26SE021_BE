using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.DismissNeedRecommendation;

public sealed record DismissNeedRecommendationCommand(Guid CompanyId, Guid BusinessNeedId, Guid RecommendedCompanyId) : ICommand<Unit>;
