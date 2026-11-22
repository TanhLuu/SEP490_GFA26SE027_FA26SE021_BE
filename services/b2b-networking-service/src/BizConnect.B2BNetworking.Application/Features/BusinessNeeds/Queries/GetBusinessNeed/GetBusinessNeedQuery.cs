using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;

public sealed record GetBusinessNeedQuery(Guid BusinessNeedId, Guid? OwnerCompanyId = null, Guid? TenantId = null) : IQuery<BusinessNeedView>;
