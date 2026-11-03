using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetB2BInteractionHistory;

public sealed record GetB2BInteractionHistoryQuery(Guid CompanyId, int Page = 1, int PageSize = 20) : IQuery<PagedResult<InteractionView>>;
