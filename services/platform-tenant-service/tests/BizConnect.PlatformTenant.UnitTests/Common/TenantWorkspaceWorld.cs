using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class TenantWorkspaceWorld
{
    internal readonly FakeTenantStore Store = new();
    internal readonly FakePrivateFiles Files = new();
    internal readonly TestAccount Actor = new();
    internal readonly TestClock Clock = new() { Now = TestData.Now.AddHours(1) };
    internal TenantAccessPolicy Access() => new(Actor);
    internal TenantOperationalPolicy Gate() => new(Store);
    internal TenantWorkspaceActions Actions() => new(Store, Gate(), Clock);
    internal void Deny(string permission) { Actor.IsSuperAdmin = false; Actor.TenantId = Guid.NewGuid(); Actor.Granted.Add(permission); }
}
