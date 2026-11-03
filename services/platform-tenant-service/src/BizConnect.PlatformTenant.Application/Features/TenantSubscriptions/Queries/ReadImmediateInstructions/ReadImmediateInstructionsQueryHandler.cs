using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.ReadImmediateInstructions;
public sealed class ReadImmediateInstructionsQueryHandler(ISubscriptionDetailStore details) : IRequestHandler<ReadImmediateInstructionsQuery, HashSet<Guid>>
{
    public async Task<HashSet<Guid>> Handle(ReadImmediateInstructionsQuery request, CancellationToken ct) => SubscriptionImmediateChangeRules.Instructions(await details.InstructionsAsync(request.Ids, ct));
}
