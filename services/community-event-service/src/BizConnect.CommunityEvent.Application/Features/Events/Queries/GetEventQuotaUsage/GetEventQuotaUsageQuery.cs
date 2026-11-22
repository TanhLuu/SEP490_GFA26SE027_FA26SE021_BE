using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventQuotaUsage;
public sealed record GetEventQuotaUsageQuery(Guid TenantId) : MediatR.IRequest<EventQuotaUsage>;
