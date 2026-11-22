using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroductions;

public sealed record GetIntroductionsQuery(Guid CompanyId, string? Status = null, int Page = 1, int PageSize = 20) : IQuery<PagedResult<IntroductionView>>;
