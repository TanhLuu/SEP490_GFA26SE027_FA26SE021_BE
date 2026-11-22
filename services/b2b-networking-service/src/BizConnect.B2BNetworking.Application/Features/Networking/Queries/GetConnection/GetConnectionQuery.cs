using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnection;

public sealed record GetConnectionQuery(Guid CompanyId, Guid ConnectionId, int ContextPage = 1, int ContextPageSize = 20) : IQuery<ConnectionDetailView>;
