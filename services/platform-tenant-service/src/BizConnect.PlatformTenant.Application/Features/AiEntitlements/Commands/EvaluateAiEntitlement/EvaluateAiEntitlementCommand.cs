using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.EvaluateAiEntitlement;
public sealed record EvaluateAiEntitlementCommand(Guid Tenant, string Capability = AiEntitlementRules.FeatureCode) : IRequest<AiEntitlementSnapshot>;
