using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroduction;

public sealed record GetIntroductionQuery(Guid CompanyId, Guid IntroductionId) : IQuery<IntroductionView>;
