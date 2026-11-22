using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;

namespace BizConnect.PlatformTenant.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class TenantOperationsWorld
{
    internal readonly FakeTenantStore Store = new();
    internal readonly TestAccount Actor = new();
    internal readonly TestClock Clock = new();
    internal TenantOperationsActions Actions() => new(Store);
    internal TenantAccessPolicy Access() => new(Actor);
}
