using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnections;

public sealed record GetConnectionsQuery(Guid CompanyId, string? Status = null, int Page = 1, int PageSize = 20, string? Direction = null, string? Keyword = null, Guid? TenantId = null, bool Messaging = false) : IQuery<PagedResult<ConnectionView>>;
