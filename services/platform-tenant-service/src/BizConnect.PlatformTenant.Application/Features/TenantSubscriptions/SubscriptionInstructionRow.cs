using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record SubscriptionInstructionRow(OutboxMessage Message, Guid TenantId, Guid PlanVersionId, SubscriptionOperation Operation);
