using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.UnitTests;
// Test-only compatibility names keep case inputs and expectations stable while invoking real CQRS handlers.
public sealed partial class TenantLifecycleTests
{
    private sealed class TenantProvisioningService(Activation repository, ITenantStorageProvisioner storage, TimeProvider timeProvider)
    {
        public Task<TenantActivationResult> CompleteAsync(Guid tenantId, CancellationToken cancellationToken) => new BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CompleteProvisioning.CompleteProvisioningCommandHandler(repository, repository, storage, timeProvider).Handle(new BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CompleteProvisioning.CompleteProvisioningCommand(tenantId), cancellationToken);
    }
}
