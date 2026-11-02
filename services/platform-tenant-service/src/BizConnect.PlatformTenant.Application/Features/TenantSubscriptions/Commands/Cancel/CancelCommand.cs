using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Cancel;
public sealed record CancelCommand(Guid TenantId, Guid SubscriptionId) : ICommand<SubscriptionResponse>;
